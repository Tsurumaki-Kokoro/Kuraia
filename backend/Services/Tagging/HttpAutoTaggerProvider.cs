using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text.Json;
using Kuraia.Backend.Application.Tagging;
using Kuraia.Backend.Configuration;
using Kuraia.Backend.Services.Settings;
using Microsoft.Extensions.Logging;

namespace Kuraia.Backend.Services.Tagging;

/// <summary>
/// 方案 B：通过标准 HTTP 接口调用独立 Python ONNX 推理容器，
/// 使主后端保持轻量 CPU 镜像且无需在容器间共享原图目录路径；支持多节点并发与故障转移。
/// </summary>
public sealed class HttpAutoTaggerProvider : IMultiNodeAutoTaggerProvider
{
    public const string Name = "pixai-http";
    public const string HttpClientName = "AutoTaggerHttpClient";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IRuntimeSettingsService _runtimeSettings;
    private readonly ILogger<HttpAutoTaggerProvider> _logger;

    public HttpAutoTaggerProvider(
        IHttpClientFactory httpClientFactory,
        IRuntimeSettingsService runtimeSettings,
        ILogger<HttpAutoTaggerProvider> logger)
    {
        _httpClientFactory = httpClientFactory;
        _runtimeSettings = runtimeSettings;
        _logger = logger;
    }

    private AutoTaggingOptions _options => _runtimeSettings.GetEffectiveAutoTagging();

    public string ProviderName => Name;
    public string ModelVersion => string.IsNullOrWhiteSpace(_options.HttpTagger.ModelVersion)
        ? "pixai-tagger-v1.0"
        : _options.HttpTagger.ModelVersion.Trim();

    public AutoTaggerProviderStatus GetStatus()
    {
        return GetStatusAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    public async Task<AutoTaggerProviderStatus> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        var nodes = await GetNodeStatusesAsync(cancellationToken);
        return BuildAggregateStatus(nodes);
    }

    public async Task<IReadOnlyList<AutoTaggerNodeStatusDto>> GetNodeStatusesAsync(CancellationToken cancellationToken = default)
    {
        var endpoints = _options.HttpTagger.GetNormalizedEndpoints();
        if (endpoints.Count == 0)
        {
            return Array.Empty<AutoTaggerNodeStatusDto>();
        }

        var tasks = endpoints.Select((url, idx) => ProbeNodeAsync(url, idx == 0, cancellationToken));
        return await Task.WhenAll(tasks);
    }

    public AutoTaggerProviderStatus BuildAggregateStatus(IReadOnlyList<AutoTaggerNodeStatusDto> nodes)
    {
        if (!_options.Enabled)
        {
            return new AutoTaggingStatusBuilder(ProviderName, ModelVersion)
                .NotReady("AutoTagging is disabled in configuration.");
        }

        if (nodes.Count == 0)
        {
            return new AutoTaggingStatusBuilder(ProviderName, ModelVersion)
                .NotReady("AutoTagging:HttpTagger:BaseUrl is not configured.");
        }

        var ready = nodes.Where(n => n.IsReady).ToList();
        if (ready.Count > 0)
        {
            var version = ready.Select(n => n.ModelVersion).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v)) ?? ModelVersion;
            var modelPath = string.Join(", ", ready.Select(n => n.BaseUrl));
            var execProvider = ready.Count == 1
                ? $"Http ({ready[0].ExecutionProvider})"
                : $"Http ({ready.Count} nodes: {string.Join(", ", ready.Select(n => n.ExecutionProvider))})";

            return new AutoTaggerProviderStatus(
                ProviderName,
                version,
                true,
                null,
                modelPath,
                execProvider);
        }

        var combinedReasons = string.Join("; ", nodes.Select(n => $"{n.BaseUrl}: {n.Reason ?? "Unavailable"}"));
        return new AutoTaggingStatusBuilder(ProviderName, ModelVersion)
            .NotReady(combinedReasons, string.Join(", ", nodes.Select(n => n.BaseUrl)));
    }

    private async Task<AutoTaggerNodeStatusDto> ProbeNodeAsync(string baseUrl, bool isPrimary, CancellationToken cancellationToken)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            using var client = CreateClient(TimeSpan.FromSeconds(2));
            using var response = await client.GetAsync($"{baseUrl}/health", cancellationToken);
            sw.Stop();

            if (!response.IsSuccessStatusCode)
            {
                return new AutoTaggerNodeStatusDto
                {
                    BaseUrl = baseUrl,
                    IsPrimary = isPrimary,
                    IsReady = false,
                    Reason = $"HTTP {(int)response.StatusCode}",
                    ModelVersion = ModelVersion,
                    ExecutionProvider = "Http",
                    LatencyMs = (int)sw.ElapsedMilliseconds
                };
            }

            var payload = await response.Content.ReadAsStringAsync(cancellationToken);
            var health = JsonSerializer.Deserialize<TaggerHealthResponse>(payload, JsonOptions);
            if (health == null)
            {
                return new AutoTaggerNodeStatusDto
                {
                    BaseUrl = baseUrl,
                    IsPrimary = isPrimary,
                    IsReady = false,
                    Reason = "Invalid health response",
                    ModelVersion = ModelVersion,
                    ExecutionProvider = "Http",
                    LatencyMs = (int)sw.ElapsedMilliseconds
                };
            }

            var version = string.IsNullOrWhiteSpace(health.ModelVersion) ? ModelVersion : health.ModelVersion;
            var ep = string.IsNullOrWhiteSpace(health.ExecutionProvider) ? "Http" : health.ExecutionProvider;
            return new AutoTaggerNodeStatusDto
            {
                BaseUrl = baseUrl,
                IsPrimary = isPrimary,
                IsReady = health.Ready,
                Reason = health.Reason,
                ModelVersion = version,
                ExecutionProvider = ep,
                LatencyMs = (int)sw.ElapsedMilliseconds
            };
        }
        catch (Exception ex)
        {
            sw.Stop();
            return new AutoTaggerNodeStatusDto
            {
                BaseUrl = baseUrl,
                IsPrimary = isPrimary,
                IsReady = false,
                Reason = ex.Message,
                ModelVersion = ModelVersion,
                ExecutionProvider = "Http",
                LatencyMs = (int)sw.ElapsedMilliseconds
            };
        }
    }

    public async Task<AutoTaggingOutput> PredictAsync(
        AutoTaggingInput input,
        CancellationToken cancellationToken = default)
    {
        var endpoints = _options.HttpTagger.GetNormalizedEndpoints();
        if (endpoints.Count == 0)
        {
            throw new InvalidOperationException("AutoTagging:HttpTagger:BaseUrl is not configured.");
        }

        Exception? lastConnectivityError = null;
        foreach (var endpoint in endpoints)
        {
            try
            {
                return await PredictOnNodeAsync(endpoint, input, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                lastConnectivityError = ex;
                _logger.LogWarning(ex, "HTTP tagger node {BaseUrl} unreachable; trying next endpoint if available.", endpoint);
            }
        }

        throw lastConnectivityError ?? new InvalidOperationException("All HTTP tagger nodes failed.");
    }

    public async Task<AutoTaggingOutput> PredictOnNodeAsync(
        string nodeBaseUrl,
        AutoTaggingInput input,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(input.PhysicalFilePath))
        {
            throw new FileNotFoundException($"Image file not found: {input.PhysicalFilePath}");
        }

        var options = _options;
        var baseUrl = nodeBaseUrl.Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            throw new InvalidOperationException("Target tagger node BaseUrl is empty.");
        }

        var thresholds = input.CategoryThresholds ?? options.HttpTagger.CategoryThresholds;
        var maxTags = input.MaxTags ?? options.HttpTagger.MaxTagsPerIllustration;

        using var client = CreateClient(TimeSpan.FromSeconds(Math.Max(10, options.HttpTagger.TimeoutSeconds)));
        using var form = new MultipartFormDataContent();

        await using var fileStream = File.OpenRead(input.PhysicalFilePath);
        using var fileContent = new StreamContent(fileStream);
        form.Add(fileContent, "file", Path.GetFileName(input.PhysicalFilePath));
        form.Add(new StringContent(JsonSerializer.Serialize(thresholds, JsonOptions)), "category_thresholds");
        form.Add(new StringContent(maxTags.ToString()), "max_tags");

        using var response = await client.PostAsync($"{baseUrl}/predict", form, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Tagger service predict failed ({(int)response.StatusCode}): {body}");
        }

        var parsed = JsonSerializer.Deserialize<TaggerPredictResponse>(body, JsonOptions)
            ?? throw new InvalidOperationException("Empty response from tagger service.");

        var tags = (parsed.Tags ?? new List<TaggerPredictedTag>())
            .Select(t => new PredictedTag(t.Name, t.Category, t.Confidence))
            .ToList();

        return new AutoTaggingOutput(tags, parsed.Rating, parsed.Caption);
    }

    public void ReleaseResources()
    {
        ReleaseResourcesAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    public async Task ReleaseResourcesAsync(CancellationToken cancellationToken = default)
    {
        var endpoints = _options.HttpTagger.GetNormalizedEndpoints();
        if (endpoints.Count == 0)
        {
            return;
        }

        await Task.WhenAll(endpoints.Select(url => ReleaseNodeResourcesAsync(url, cancellationToken)));
    }

    public async Task ReleaseNodeResourcesAsync(string nodeBaseUrl, CancellationToken cancellationToken = default)
    {
        var baseUrl = nodeBaseUrl?.Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            return;
        }

        try
        {
            using var client = CreateClient(TimeSpan.FromSeconds(5));
            using var response = await client.PostAsync($"{baseUrl}/unload", null, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("Requested remote HTTP tagger at {BaseUrl} to release model resources.", baseUrl);
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to call /unload on remote tagger at {BaseUrl}.", baseUrl);
        }
    }

    private HttpClient CreateClient(TimeSpan timeout)
    {
        var client = _httpClientFactory.CreateClient(HttpClientName);
        client.Timeout = timeout;
        if (!string.IsNullOrWhiteSpace(_options.HttpTagger.ApiKey))
        {
            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", _options.HttpTagger.ApiKey.Trim());
        }
        return client;
    }

    private sealed record AutoTaggingStatusBuilder(string ProviderName, string ModelVersion)
    {
        public AutoTaggerProviderStatus NotReady(string reason, string? modelPath = null)
            => new(ProviderName, ModelVersion, false, reason, modelPath, "Http");
    }

    private sealed class TaggerHealthResponse
    {
        public bool Ready { get; set; }
        public string? Reason { get; set; }
        public string? ModelVersion { get; set; }
        public string? ExecutionProvider { get; set; }
    }

    private sealed class TaggerPredictResponse
    {
        public List<TaggerPredictedTag>? Tags { get; set; }
        public string? Rating { get; set; }
        public string? Caption { get; set; }
    }

    private sealed class TaggerPredictedTag
    {
        public string Name { get; set; } = string.Empty;
        public string? Category { get; set; }
        public float? Confidence { get; set; }
    }
}
