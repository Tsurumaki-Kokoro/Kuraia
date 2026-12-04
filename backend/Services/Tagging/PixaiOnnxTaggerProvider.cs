using System.Text.Json;
using Kuraia.Backend.Configuration;
using Kuraia.Backend.Services.Images;
using Kuraia.Backend.Services.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using NetVips;

namespace Kuraia.Backend.Services.Tagging;

public sealed class PixaiOnnxTaggerProvider : IAutoTaggerProvider, IDisposable
{
    public const string Name = "pixai-onnx";

    private readonly IRuntimeSettingsService _runtimeSettings;
    private readonly ILogger<PixaiOnnxTaggerProvider> _logger;
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private readonly SemaphoreSlim _inferLock = new(1, 1);

    private InferenceSession? _session;
    private ModelConfig? _config;
    private float[]? _reusableInputBuffer;
    private string _inputName = "pixel_values";
    private string _outputName = "logits";
    private int _inputSize = 1008;
    private string _activeExecutionProvider = "Lazy (Not loaded)";
    private bool _disposed;

    public PixaiOnnxTaggerProvider(
        IRuntimeSettingsService runtimeSettings,
        ILogger<PixaiOnnxTaggerProvider> logger)
    {
        _runtimeSettings = runtimeSettings;
        _logger = logger;
    }

    private AutoTaggingOptions _options => _runtimeSettings.GetEffectiveAutoTagging();

    public string ProviderName => Name;
    public string ModelVersion => string.IsNullOrWhiteSpace(_options.PixaiOnnx.ModelVersion)
        ? "pixai-tagger-v1.0"
        : _options.PixaiOnnx.ModelVersion.Trim();

    public AutoTaggerProviderStatus GetStatus()
    {
        if (!_options.Enabled)
        {
            return new AutoTaggerProviderStatus(
                ProviderName,
                ModelVersion,
                false,
                "AutoTagging is disabled in configuration.",
                null,
                _activeExecutionProvider);
        }

        var onnx = _options.PixaiOnnx;
        if (string.IsNullOrWhiteSpace(onnx.ModelDirectory))
        {
            return new AutoTaggerProviderStatus(
                ProviderName,
                ModelVersion,
                false,
                "AutoTagging:PixaiOnnx:ModelDirectory is not configured.",
                null,
                _activeExecutionProvider);
        }

        var modelPath = Path.Combine(onnx.ModelDirectory, onnx.ModelFileName);
        var configPath = Path.Combine(onnx.ModelDirectory, onnx.ConfigFileName);

        if (!File.Exists(modelPath))
        {
            return new AutoTaggerProviderStatus(
                ProviderName,
                ModelVersion,
                false,
                $"ONNX model file not found: {modelPath}",
                modelPath,
                _activeExecutionProvider);
        }

        if (!File.Exists(configPath))
        {
            return new AutoTaggerProviderStatus(
                ProviderName,
                ModelVersion,
                false,
                $"Model config file not found: {configPath}",
                modelPath,
                _activeExecutionProvider);
        }

        var epLabel = _session != null
            ? _activeExecutionProvider
            : $"Lazy ({onnx.ExecutionProvider})";

        return new AutoTaggerProviderStatus(
            ProviderName,
            ModelVersion,
            true,
            null,
            modelPath,
            epLabel);
    }

    public async Task<AutoTaggingOutput> PredictAsync(
        AutoTaggingInput input,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!File.Exists(input.PhysicalFilePath))
        {
            throw new FileNotFoundException($"Image file not found: {input.PhysicalFilePath}");
        }

        await EnsureInitializedAsync(cancellationToken);

        await _inferLock.WaitAsync(cancellationToken);
        try
        {
            var session = _session!;
            var config = _config!;
            var requiredLength = 3 * _inputSize * _inputSize;

            if (_reusableInputBuffer == null || _reusableInputBuffer.Length != requiredLength)
            {
                _reusableInputBuffer = new float[requiredLength];
            }

            var buffer = _reusableInputBuffer;

            cancellationToken.ThrowIfCancellationRequested();

            await Task.Run(
                () => PreprocessImageToNchwBuffer(input.PhysicalFilePath, _inputSize, buffer),
                cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();

            var inputTensor = new DenseTensor<float>(buffer, new[] { 1, 3, _inputSize, _inputSize });
            var inputs = new List<NamedOnnxValue>
            {
                NamedOnnxValue.CreateFromTensor(_inputName, inputTensor)
            };

            float[] scores = await Task.Run(() =>
            {
                using var results = session.Run(inputs);
                var outputValue = results.FirstOrDefault(r => r.Name == _outputName) ?? results.First();
                return outputValue.AsEnumerable<float>().ToArray();
            }, cancellationToken);

            return PostprocessScores(scores, config, input);
        }
        finally
        {
            _inferLock.Release();
        }
    }

    public void ReleaseResources()
    {
        if (_disposed) return;

        _initLock.Wait();
        _inferLock.Wait();
        try
        {
            if (_session != null)
            {
                _session.Dispose();
                _session = null;
                _logger.LogInformation("Released PixAI ONNX InferenceSession resources.");
            }

            _config = null;
            _reusableInputBuffer = null;
            _activeExecutionProvider = $"Lazy ({_options.PixaiOnnx.ExecutionProvider})";
        }
        finally
        {
            _inferLock.Release();
            _initLock.Release();
        }

        try
        {
            Cache.Max = 0;
        }
        catch
        {
            // Ignore NetVips cache clear errors
        }

        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
    }

    private async Task EnsureInitializedAsync(CancellationToken cancellationToken)
    {
        if (_session != null && _config != null)
        {
            return;
        }

        await _initLock.WaitAsync(cancellationToken);
        try
        {
            if (_session != null && _config != null)
            {
                return;
            }

            var status = GetStatus();
            if (!status.IsReady)
            {
                throw new InvalidOperationException(status.Reason ?? "PixAI ONNX model is not ready.");
            }

            var onnx = _options.PixaiOnnx;
            var modelPath = Path.Combine(onnx.ModelDirectory, onnx.ModelFileName);
            var configPath = Path.Combine(onnx.ModelDirectory, onnx.ConfigFileName);

            var configJson = await File.ReadAllTextAsync(configPath, cancellationToken);
            var parsedConfig = ParseModelConfig(configJson);

            var session = CreateInferenceSession(modelPath, onnx, out var usedEp);
            var inputMeta = session.InputMetadata.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(inputMeta.Key))
            {
                _inputName = inputMeta.Key;
                var dims = inputMeta.Value.Dimensions;
                if (dims.Length == 4 && dims[2] > 0)
                {
                    _inputSize = dims[2];
                }
                else if (parsedConfig.ImageSize > 0)
                {
                    _inputSize = parsedConfig.ImageSize;
                }
            }

            var outputMeta = session.OutputMetadata.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(outputMeta.Key))
            {
                _outputName = outputMeta.Key;
            }

            _config = parsedConfig;
            _session = session;
            _activeExecutionProvider = usedEp;

            _logger.LogInformation(
                "Loaded PixAI ONNX model from {ModelPath} using {ExecutionProvider} (input={InputName}[1,3,{Size},{Size}], output={OutputName}, tags={TagCount})",
                modelPath,
                usedEp,
                _inputName,
                _inputSize,
                _inputSize,
                _outputName,
                parsedConfig.Tags.Count);
        }
        finally
        {
            _initLock.Release();
        }
    }

    private InferenceSession CreateInferenceSession(
        string modelPath,
        PixaiOnnxOptions onnx,
        out string activeEp)
    {
        var epPreference = (onnx.ExecutionProvider ?? "Cpu").Trim();
        var useCoreMl = OperatingSystem.IsMacOS() &&
                        string.Equals(epPreference, "CoreML", StringComparison.OrdinalIgnoreCase);

        if (useCoreMl)
        {
            try
            {
                var coreMlOptions = BuildSessionOptions(onnx);
                coreMlOptions.AppendExecutionProvider_CoreML((CoreMLFlags)0);
                var session = new InferenceSession(modelPath, coreMlOptions);
                activeEp = "CoreML";
                return session;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "CoreML Execution Provider initialization failed; falling back to CPU.");
            }
        }

        var cpuOptions = BuildSessionOptions(onnx);
        activeEp = "Cpu";
        return new InferenceSession(modelPath, cpuOptions);
    }

    private static Microsoft.ML.OnnxRuntime.SessionOptions BuildSessionOptions(PixaiOnnxOptions onnx)
    {
        var sessionOptions = new Microsoft.ML.OnnxRuntime.SessionOptions
        {
            GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL,
            EnableCpuMemArena = false,
            EnableMemoryPattern = false,
            InterOpNumThreads = 1,
            IntraOpNumThreads = onnx.IntraOpNumThreads > 0
                ? onnx.IntraOpNumThreads
                : Math.Clamp(Environment.ProcessorCount / 2, 1, 4)
        };

        return sessionOptions;
    }

    /// <summary>
    /// 与 HuggingFace tagger_pipeline.py 中 RescalePadProcessor 完全一致的预处理：
    /// 1) 透明图白底合成 2) 等比缩放 3) 居中黑边填充 4) NCHW [-1, 1] 归一化
    /// </summary>
    private static void PreprocessImageToNchwBuffer(string filePath, int targetSize, float[] buffer)
    {
        using var raw = ResilientVipsLoader.LoadImage(filePath, Enums.Access.Sequential);
        using var oriented = raw.Autorot();

        Image? flattened = null;
        Image? colourspaced = null;
        Image? threeBand = null;
        Image? ucharImage = null;
        Image? resized = null;
        Image? padded = null;

        try
        {
            Image current = oriented;

            if (current.HasAlpha())
            {
                flattened = current.Flatten(background: new[] { 255.0, 255.0, 255.0 });
                current = flattened;
            }

            if (current.Interpretation != Enums.Interpretation.Srgb || current.Bands < 3)
            {
                colourspaced = current.Colourspace(Enums.Interpretation.Srgb);
                current = colourspaced;
            }

            if (current.Bands > 3)
            {
                threeBand = current.ExtractBand(0, n: 3);
                current = threeBand;
            }

            if (current.Format != Enums.BandFormat.Uchar)
            {
                ucharImage = current.Cast(Enums.BandFormat.Uchar);
                current = ucharImage;
            }

            var w = current.Width;
            var h = current.Height;
            var scale = Math.Min((double)targetSize / h, (double)targetSize / w);
            var newW = Math.Max(1, (int)(w * scale));
            var newH = Math.Max(1, (int)(h * scale));

            if (newW != w || newH != h)
            {
                resized = current.Resize((double)newW / w, vscale: (double)newH / h, kernel: Enums.Kernel.Linear);
                current = resized;
            }

            var left = (targetSize - current.Width) / 2;
            var top = (targetSize - current.Height) / 2;

            if (current.Width != targetSize || current.Height != targetSize)
            {
                padded = current.Embed(left, top, targetSize, targetSize, extend: Enums.Extend.Black);
                current = padded;
            }

            var bytes = current.WriteToMemory<byte>();
            var planeSize = targetSize * targetSize;

            const float scaleFactor = 2.0f / 255.0f;
            for (int i = 0, b = 0; i < planeSize; i++, b += 3)
            {
                buffer[i] = bytes[b] * scaleFactor - 1.0f;
                buffer[planeSize + i] = bytes[b + 1] * scaleFactor - 1.0f;
                buffer[2 * planeSize + i] = bytes[b + 2] * scaleFactor - 1.0f;
            }
        }
        finally
        {
            padded?.Dispose();
            resized?.Dispose();
            ucharImage?.Dispose();
            threeBand?.Dispose();
            colourspaced?.Dispose();
            flattened?.Dispose();
        }
    }

    private AutoTaggingOutput PostprocessScores(float[] scores, ModelConfig config, AutoTaggingInput input)
    {
        var shouldSigmoid = _options.PixaiOnnx.ApplySigmoid ?? NeedsSigmoid(scores);
        var probabilities = new float[scores.Length];

        if (shouldSigmoid)
        {
            for (int i = 0; i < scores.Length; i++)
            {
                probabilities[i] = 1.0f / (1.0f + MathF.Exp(-scores[i]));
            }
        }
        else
        {
            Array.Copy(scores, probabilities, scores.Length);
        }

        var predictedTags = new List<PredictedTag>();
        string? resolvedRating = null;
        float bestRatingScore = -1f;

        var offset = 0;
        foreach (var (category, count) in config.Splits)
        {
            if (offset >= probabilities.Length)
            {
                break;
            }

            var sliceLength = Math.Min(count, probabilities.Length - offset);

            if (string.Equals(category, "rating", StringComparison.OrdinalIgnoreCase))
            {
                for (int i = 0; i < sliceLength; i++)
                {
                    var idx = offset + i;
                    var score = probabilities[idx];
                    if (score > bestRatingScore)
                    {
                        bestRatingScore = score;
                        resolvedRating = MapRatingTag(config.Tags[idx]);
                    }
                }

                offset += sliceLength;
                continue;
            }

            var threshold = ResolveThreshold(category, input, config);
            for (int i = 0; i < sliceLength; i++)
            {
                var idx = offset + i;
                var score = probabilities[idx];
                if (score >= threshold)
                {
                    predictedTags.Add(new PredictedTag(
                        config.Tags[idx],
                        category.ToLowerInvariant(),
                        score));
                }
            }

            offset += sliceLength;
        }

        var maxTags = input.MaxTags ?? _options.PixaiOnnx.MaxTagsPerIllustration;
        if (maxTags > 0 && predictedTags.Count > maxTags)
        {
            predictedTags = predictedTags
                .OrderByDescending(t => t.Confidence ?? 0f)
                .Take(maxTags)
                .ToList();
        }
        else
        {
            predictedTags = predictedTags
                .OrderByDescending(t => t.Confidence ?? 0f)
                .ToList();
        }

        return new AutoTaggingOutput(predictedTags, resolvedRating);
    }

    private float ResolveThreshold(string category, AutoTaggingInput input, ModelConfig config)
    {
        if (input.CategoryThresholds != null &&
            input.CategoryThresholds.TryGetValue(category, out var reqThreshold))
        {
            return reqThreshold;
        }

        if (_options.PixaiOnnx.CategoryThresholds.TryGetValue(category, out var cfgThreshold))
        {
            return cfgThreshold;
        }

        if (config.BestThresholds.TryGetValue(category, out var modelThreshold))
        {
            return modelThreshold;
        }

        return input.ConfidenceThreshold;
    }

    private static bool NeedsSigmoid(float[] scores)
    {
        for (int i = 0; i < Math.Min(scores.Length, 256); i++)
        {
            if (scores[i] < 0f || scores[i] > 1f)
            {
                return true;
            }
        }

        return false;
    }

    private static string? MapRatingTag(string tagName)
    {
        return tagName.Trim().ToLowerInvariant() switch
        {
            "rating:g" or "general" => "general",
            "rating:s" or "sensitive" => "sensitive",
            "rating:q" or "questionable" => "questionable",
            "rating:e" or "explicit" => "explicit",
            _ => null
        };
    }

    private static ModelConfig ParseModelConfig(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var imgSize = root.TryGetProperty("img_size", out var imgSizeEl) && imgSizeEl.TryGetInt32(out var parsedSize)
            ? parsedSize
            : 1008;

        var tags = new List<string>();
        if (root.TryGetProperty("tags", out var tagsEl) && tagsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in tagsEl.EnumerateArray())
            {
                tags.Add(item.GetString() ?? string.Empty);
            }
        }

        var splits = new List<(string Category, int Count)>();
        if (root.TryGetProperty("tags_split", out var splitEl) && splitEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var pair in splitEl.EnumerateArray())
            {
                if (pair.ValueKind == JsonValueKind.Array && pair.GetArrayLength() >= 2)
                {
                    var cat = pair[0].GetString() ?? "general";
                    var count = pair[1].GetInt32();
                    splits.Add((cat, count));
                }
            }
        }

        if (splits.Count == 0 && tags.Count > 0)
        {
            splits.Add(("general", tags.Count));
        }

        var bestThresholds = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        if (root.TryGetProperty("category_best_threshold", out var threshEl) && threshEl.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in threshEl.EnumerateObject())
            {
                if (prop.Value.TryGetSingle(out var val))
                {
                    bestThresholds[prop.Name] = val;
                }
            }
        }

        return new ModelConfig(imgSize, tags, splits, bestThresholds);
    }

    public void Dispose()
    {
        if (_disposed) return;
        ReleaseResources();
        _disposed = true;
        _initLock.Dispose();
        _inferLock.Dispose();
    }

    private sealed record ModelConfig(
        int ImageSize,
        List<string> Tags,
        List<(string Category, int Count)> Splits,
        Dictionary<string, float> BestThresholds);
}
