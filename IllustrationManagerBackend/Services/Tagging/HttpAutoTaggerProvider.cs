using System.Net.Http.Headers;
using System.Text.Json;
using IllustrationManagerBackend.Configuration;
using IllustrationManagerBackend.Services.Settings;
using Microsoft.Extensions.Logging;

namespace IllustrationManagerBackend.Services.Tagging;

/// <summary>
/// 方案 B：通过标准 HTTP 接口调用独立 Python ONNX 推理容器，
/// 使主后端保持轻量 CPU 镜像且无需在容器间共享原图目录路径。
/// </summary>
public sealed class HttpAutoTaggerProvider : IAutoTaggerProvider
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
        if (!_options.Enabled)
        {
            return new AutoTaggingStatusBuilder(ProviderName, ModelVersion)
                .NotReady("AutoTagging is disabled in configuration.");
        }

        var baseUrl = _options.HttpTagger.BaseUrl?.Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            return new AutoTaggingStatusBuilder(ProviderName, ModelVersion)
                .NotReady("AutoTagging:HttpTagger:BaseUrl is not configured.");
        }

        try
        {
            using var client = CreateClient(TimeSpan.FromSeconds(2));
            using var response = await client.GetAsync($"{baseUrl}/health", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new AutoTaggingStatusBuilder(ProviderName, ModelVersion)
                    .NotReady($"Tagger service returned HTTP {(int)response.StatusCode}.", baseUrl);
            }

            var payload = await response.Content.ReadAsStringAsync(cancellationToken);
            var health = JsonSerializer.Deserialize<TaggerHealthResponse>(payload, JsonOptions);
            if (health == null)
            {
                return new AutoTaggingStatusBuilder(ProviderName, ModelVersion)
                    .NotReady("Invalid health response from tagger service.", baseUrl);
            }

            var version = string.IsNullOrWhiteSpace(health.ModelVersion) ? ModelVersion : health.ModelVersion;
            var ep = string.IsNullOrWhiteSpace(health.ExecutionProvider) ? "Http" : $"Http ({health.ExecutionProvider})";
            return new AutoTaggerProviderStatus(
                ProviderName,
                version,
                health.Ready,
                health.Reason,
                baseUrl,
                ep);
        }
        catch (Exception ex)
        {
            return new AutoTaggingStatusBuilder(ProviderName, ModelVersion)
                .NotReady($"Cannot reach tagger service at {baseUrl}: {ex.Message}", baseUrl);
        }
    }

    public async Task<AutoTaggingOutput> PredictAsync(
        AutoTaggingInput input,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(input.PhysicalFilePath))
        {
            throw new FileNotFoundException($"Image file not found: {input.PhysicalFilePath}");
        }

        var options = _options;
        var baseUrl = options.HttpTagger.BaseUrl?.Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            throw new InvalidOperationException("AutoTagging:HttpTagger:BaseUrl is not configured.");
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
        var baseUrl = _options.HttpTagger.BaseUrl?.Trim().TrimEnd('/');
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
