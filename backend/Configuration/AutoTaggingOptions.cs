namespace Kuraia.Backend.Configuration;

public sealed class AutoTaggingOptions
{
    public const string SectionName = "AutoTagging";

    public bool Enabled { get; set; } = true;
    public string DefaultProvider { get; set; } = "pixai-onnx";
    public PixaiOnnxOptions PixaiOnnx { get; set; } = new();
    public HttpTaggerOptions HttpTagger { get; set; } = new();
    public ExternalLlmOptions ExternalLlm { get; set; } = new();
}

public sealed class HttpTaggerOptions
{
    public string BaseUrl { get; set; } = "http://localhost:8000";
    public List<string> AdditionalEndpoints { get; set; } = new();
    public string ModelVersion { get; set; } = "pixai-tagger-v1.0";
    public int TimeoutSeconds { get; set; } = 120;
    public int ConcurrencyPerNode { get; set; } = 2;
    public int BatchSize { get; set; } = 4;
    public bool PreResizeBeforeUpload { get; set; } = true;
    public int PreResizeMaxEdge { get; set; } = 1008;
    public bool UnloadAfterJob { get; set; } = true;
    public int MaxTagsPerIllustration { get; set; } = 60;
    public string? ApiKey { get; set; }

    public Dictionary<string, float> CategoryThresholds { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["general"] = 0.30f,
        ["character"] = 0.45f,
        ["copyright"] = 0.35f,
        ["style"] = 0.35f,
        ["meta"] = 0.30f
    };

    public List<string> GetNormalizedEndpoints()
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void TryAdd(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return;
            var trimmed = raw.Trim().TrimEnd('/');
            if (trimmed.Length == 0) return;
            if (seen.Add(trimmed))
            {
                result.Add(trimmed);
            }
        }

        TryAdd(BaseUrl);
        foreach (var extra in AdditionalEndpoints ?? [])
        {
            TryAdd(extra);
        }

        return result;
    }
}

public sealed class PixaiOnnxOptions
{
    public string ModelDirectory { get; set; } = string.Empty;
    public string ModelFileName { get; set; } = "model.onnx";
    public string ConfigFileName { get; set; } = "config.json";
    public string ModelVersion { get; set; } = "pixai-tagger-v1.0";
    public string ExecutionProvider { get; set; } = "Cpu"; // Cpu | CoreML
    public bool UnloadAfterJob { get; set; } = true;
    public int IntraOpNumThreads { get; set; }
    public int MaxTagsPerIllustration { get; set; } = 60;
    public bool? ApplySigmoid { get; set; }

    public Dictionary<string, float> CategoryThresholds { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["general"] = 0.30f,
        ["character"] = 0.45f,
        ["copyright"] = 0.35f,
        ["style"] = 0.35f,
        ["meta"] = 0.30f
    };
}

/// <summary>
/// 预留标准外部容器（如 Ollama / vLLM / OpenAI 兼容视觉模型服务）的连接配置。
/// </summary>
public sealed class ExternalLlmOptions
{
    public bool Enabled { get; set; }
    public string Protocol { get; set; } = "openai"; // openai | ollama
    public string BaseUrl { get; set; } = "http://localhost:11434";
    public string Model { get; set; } = string.Empty;
    public string? ApiKey { get; set; }
    public int TimeoutSeconds { get; set; } = 120;
    public string? SystemPrompt { get; set; }
}
