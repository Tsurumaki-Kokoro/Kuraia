using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using Kuraia.Backend.Application.Jobs;
using Kuraia.Backend.Application.Settings;
using Kuraia.Backend.Configuration;
using Kuraia.Backend.Domain;
using Kuraia.Backend.Infrastructure.Persistence;
using Kuraia.Backend.Services.Paths;
using Kuraia.Backend.Services.Tagging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Kuraia.Backend.Services.Settings;

public sealed class RuntimeSettingsService : IRuntimeSettingsService
{
    public const string AutomationKey = "automation";
    public const string AutoTaggingKey = "auto-tagging";
    public const string PixivKey = "pixiv";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly StorageOptions _defaultStorage;
    private readonly AutomationOptions _defaultAutomation;
    private readonly AutoTaggingOptions _defaultAutoTagging;
    private readonly PixivOptions _defaultPixiv;
    private readonly ILogger<RuntimeSettingsService> _logger;

    private readonly object _cacheLock = new();
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private volatile SettingsSnapshot _snapshot = SettingsSnapshot.Empty;
    private CancellationTokenSource _changeCts = new();
    private volatile bool _initialized;

    public RuntimeSettingsService(
        IServiceScopeFactory scopeFactory,
        IOptions<StorageOptions> defaultStorage,
        IOptions<AutomationOptions> defaultAutomation,
        IOptions<AutoTaggingOptions> defaultAutoTagging,
        IOptions<PixivOptions> defaultPixiv,
        ILogger<RuntimeSettingsService> logger)
    {
        _scopeFactory = scopeFactory;
        _defaultStorage = defaultStorage.Value;
        _defaultAutomation = defaultAutomation.Value;
        _defaultAutoTagging = defaultAutoTagging.Value;
        _defaultPixiv = defaultPixiv.Value;
        _logger = logger;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await ReloadFromDatabaseAsync(cancellationToken);
    }

    public CancellationToken GetChangeToken()
    {
        lock (_cacheLock)
        {
            return _changeCts.Token;
        }
    }

    public async Task WaitForChangeAsync(CancellationToken cancellationToken = default)
    {
        var changeToken = GetChangeToken();
        if (changeToken.IsCancellationRequested)
        {
            return;
        }

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(changeToken, cancellationToken);
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var reg = linked.Token.Register(static state => ((TaskCompletionSource)state!).TrySetResult(), tcs);
        await tcs.Task;
    }

    public AutomationOptions GetEffectiveAutomation()
    {
        EnsureInitializedSync();
        var ov = _snapshot.Automation;
        if (ov == null)
        {
            return new AutomationOptions
            {
                AutoImportEnabled = _defaultAutomation.AutoImportEnabled,
                ImportIntervalMinutes = Math.Clamp(_defaultAutomation.ImportIntervalMinutes, 1, 1440),
                InitialDelaySeconds = Math.Clamp(_defaultAutomation.InitialDelaySeconds, 5, 3600)
            };
        }

        return new AutomationOptions
        {
            AutoImportEnabled = ov.AutoImportEnabled,
            ImportIntervalMinutes = Math.Clamp(ov.ImportIntervalMinutes, 1, 1440),
            InitialDelaySeconds = Math.Clamp(ov.InitialDelaySeconds, 5, 3600)
        };
    }

    public AutoTaggingOptions GetEffectiveAutoTagging()
    {
        EnsureInitializedSync();
        var ov = _snapshot.AutoTagging;

        var baseOnnx = _defaultAutoTagging.PixaiOnnx;
        var baseHttp = _defaultAutoTagging.HttpTagger;
        var baseLlm = _defaultAutoTagging.ExternalLlm;

        var onnxThresholds = new Dictionary<string, float>(baseOnnx.CategoryThresholds, StringComparer.OrdinalIgnoreCase);
        var httpThresholds = new Dictionary<string, float>(baseHttp.CategoryThresholds, StringComparer.OrdinalIgnoreCase);

        if (ov?.CategoryThresholds != null)
        {
            foreach (var (key, value) in ov.CategoryThresholds)
            {
                if (!string.IsNullOrWhiteSpace(key) && float.IsFinite(value))
                {
                    var clamped = Math.Clamp(value, 0.05f, 0.95f);
                    onnxThresholds[key.Trim().ToLowerInvariant()] = clamped;
                    httpThresholds[key.Trim().ToLowerInvariant()] = clamped;
                }
            }
        }

        var maxTags = ov != null
            ? Math.Clamp(ov.MaxTagsPerIllustration, 1, 200)
            : _defaultAutoTagging.PixaiOnnx.MaxTagsPerIllustration;

        var unload = ov?.UnloadAfterJob ?? baseOnnx.UnloadAfterJob;

        return new AutoTaggingOptions
        {
            Enabled = ov?.Enabled ?? _defaultAutoTagging.Enabled,
            DefaultProvider = _defaultAutoTagging.DefaultProvider,
            PixaiOnnx = new PixaiOnnxOptions
            {
                ModelDirectory = baseOnnx.ModelDirectory,
                ModelFileName = baseOnnx.ModelFileName,
                ConfigFileName = baseOnnx.ConfigFileName,
                ModelVersion = baseOnnx.ModelVersion,
                ExecutionProvider = baseOnnx.ExecutionProvider,
                UnloadAfterJob = ov?.UnloadAfterJob ?? baseOnnx.UnloadAfterJob,
                IntraOpNumThreads = baseOnnx.IntraOpNumThreads,
                MaxTagsPerIllustration = ov != null ? maxTags : baseOnnx.MaxTagsPerIllustration,
                ApplySigmoid = baseOnnx.ApplySigmoid,
                CategoryThresholds = onnxThresholds
            },
            HttpTagger = new HttpTaggerOptions
            {
                BaseUrl = NormalizeEndpointUrl(ov?.HttpTagger?.BaseUrl) ?? baseHttp.BaseUrl,
                AdditionalEndpoints = NormalizeEndpointList(
                    ov?.HttpTagger?.AdditionalEndpoints ?? baseHttp.AdditionalEndpoints,
                    NormalizeEndpointUrl(ov?.HttpTagger?.BaseUrl) ?? baseHttp.BaseUrl),
                ModelVersion = baseHttp.ModelVersion,
                TimeoutSeconds = ov?.HttpTagger != null
                    ? Math.Clamp(ov.HttpTagger.TimeoutSeconds, 10, 600)
                    : baseHttp.TimeoutSeconds,
                ConcurrencyPerNode = ov?.HttpTagger != null
                    ? Math.Clamp(ov.HttpTagger.ConcurrencyPerNode, 1, 16)
                    : baseHttp.ConcurrencyPerNode,
                BatchSize = ov?.HttpTagger != null
                    ? Math.Clamp(ov.HttpTagger.BatchSize, 1, 32)
                    : baseHttp.BatchSize,
                PreResizeBeforeUpload = ov?.HttpTagger?.PreResizeBeforeUpload ?? baseHttp.PreResizeBeforeUpload,
                PreResizeMaxEdge = ov?.HttpTagger != null
                    ? Math.Clamp(ov.HttpTagger.PreResizeMaxEdge, 448, 2048)
                    : baseHttp.PreResizeMaxEdge,
                UnloadAfterJob = unload,
                MaxTagsPerIllustration = ov != null ? maxTags : baseHttp.MaxTagsPerIllustration,
                ApiKey = baseHttp.ApiKey,
                CategoryThresholds = httpThresholds
            },
            ExternalLlm = new ExternalLlmOptions
            {
                Enabled = ov?.ExternalLlm?.Enabled ?? baseLlm.Enabled,
                Protocol = string.IsNullOrWhiteSpace(ov?.ExternalLlm?.Protocol) ? baseLlm.Protocol : ov.ExternalLlm.Protocol.Trim(),
                BaseUrl = string.IsNullOrWhiteSpace(ov?.ExternalLlm?.BaseUrl) ? baseLlm.BaseUrl : ov.ExternalLlm.BaseUrl.Trim(),
                Model = ov?.ExternalLlm?.Model?.Trim() ?? baseLlm.Model,
                ApiKey = baseLlm.ApiKey,
                TimeoutSeconds = ov?.ExternalLlm != null
                    ? Math.Clamp(ov.ExternalLlm.TimeoutSeconds, 5, 600)
                    : baseLlm.TimeoutSeconds,
                SystemPrompt = baseLlm.SystemPrompt
            }
        };
    }

    public PixivOptions GetEffectivePixiv()
    {
        EnsureInitializedSync();
        var ov = _snapshot.Pixiv;
        if (ov == null)
        {
            return new PixivOptions
            {
                Enabled = _defaultPixiv.Enabled,
                RefreshToken = _defaultPixiv.RefreshToken,
                TokenStorePath = _defaultPixiv.TokenStorePath,
                ProxyUrl = _defaultPixiv.ProxyUrl,
                AcceptLanguage = _defaultPixiv.AcceptLanguage,
                MinDelayMs = _defaultPixiv.MinDelayMs,
                MaxDelayMs = _defaultPixiv.MaxDelayMs,
                MaxRetriesOnRateLimit = _defaultPixiv.MaxRetriesOnRateLimit,
                MaxConsecutiveFailures = _defaultPixiv.MaxConsecutiveFailures,
                DownloadAuthorAvatars = _defaultPixiv.DownloadAuthorAvatars,
                SyncTags = _defaultPixiv.SyncTags,
                CustomFilenamePatterns = new List<string>(_defaultPixiv.CustomFilenamePatterns)
            };
        }

        var minDelay = Math.Clamp(ov.MinDelayMs, 200, 60000);
        var maxDelay = Math.Clamp(ov.MaxDelayMs, minDelay, 120000);

        return new PixivOptions
        {
            Enabled = ov.Enabled,
            RefreshToken = _defaultPixiv.RefreshToken,
            TokenStorePath = _defaultPixiv.TokenStorePath,
            ProxyUrl = string.IsNullOrWhiteSpace(ov.ProxyUrl) ? null : ov.ProxyUrl.Trim(),
            AcceptLanguage = string.IsNullOrWhiteSpace(ov.AcceptLanguage) ? "zh-cn" : ov.AcceptLanguage.Trim(),
            MinDelayMs = minDelay,
            MaxDelayMs = maxDelay,
            MaxRetriesOnRateLimit = Math.Clamp(ov.MaxRetriesOnRateLimit, 0, 10),
            MaxConsecutiveFailures = Math.Clamp(ov.MaxConsecutiveFailures, 1, 50),
            DownloadAuthorAvatars = ov.DownloadAuthorAvatars,
            SyncTags = ov.SyncTags,
            CustomFilenamePatterns = (ov.CustomFilenamePatterns ?? new List<string>())
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => p.Trim())
                .Distinct()
                .ToList()
        };
    }

    public async Task<RuntimeSettingsDto> GetSettingsDtoAsync(CancellationToken cancellationToken = default)
    {
        if (!_initialized)
        {
            await ReloadFromDatabaseAsync(cancellationToken);
        }

        using var scope = _scopeFactory.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var pathResolver = sp.GetRequiredService<IStoragePathResolver>();
        var providerResolver = sp.GetRequiredService<IAutoTaggerProviderResolver>();
        var env = sp.GetRequiredService<IHostEnvironment>();

        var automation = GetEffectiveAutomation();
        var autoTagging = GetEffectiveAutoTagging();
        var pixiv = GetEffectivePixiv();
        var roots = pathResolver.GetConfiguredRoots();

        var isHttp = string.Equals(autoTagging.DefaultProvider, HttpAutoTaggerProvider.Name, StringComparison.OrdinalIgnoreCase);
        var activeThresholds = isHttp ? autoTagging.HttpTagger.CategoryThresholds : autoTagging.PixaiOnnx.CategoryThresholds;
        var activeMaxTags = isHttp ? autoTagging.HttpTagger.MaxTagsPerIllustration : autoTagging.PixaiOnnx.MaxTagsPerIllustration;
        var activeUnload = isHttp ? autoTagging.HttpTagger.UnloadAfterJob : autoTagging.PixaiOnnx.UnloadAfterJob;

        var provider = providerResolver.Resolve();
        var providerStatus = await provider.GetStatusAsync(cancellationToken);

        var activeIllustrations = await db.Illustrations.LongCountAsync(i => !i.IsDeleted, cancellationToken);
        var totalTags = await db.Tags.LongCountAsync(cancellationToken);
        var totalAuthors = await db.Authors.LongCountAsync(cancellationToken);
        var totalFiles = await db.IllustrationFiles.LongCountAsync(f => !f.Illustration.IsDeleted, cancellationToken);
        var activeJobCount = await db.BackgroundJobs.CountAsync(
            j => j.Status == BackgroundJobStatuses.Queued || j.Status == BackgroundJobStatuses.Running,
            cancellationToken);

        var mediaRoot = string.IsNullOrWhiteSpace(_defaultStorage.MediaRoot)
            ? string.Empty
            : _defaultStorage.MediaRoot.Trim();
        var dataRoot = _defaultStorage.ResolveDataRoot() ?? string.Empty;
        var thumbnailRoot = _defaultStorage.ResolveThumbnailRoot() ?? string.Empty;
        var glossaryDir = string.IsNullOrWhiteSpace(dataRoot)
            ? "dictionaries"
            : Path.Combine(dataRoot, "dictionaries");
        var appVersion = Assembly.GetEntryAssembly()?.GetName().Version?.ToString(3) ?? "1.0.0";

        return new RuntimeSettingsDto
        {
            Automation = new AutomationSettingsDto
            {
                AutoImportEnabled = automation.AutoImportEnabled,
                ImportIntervalMinutes = automation.ImportIntervalMinutes,
                InitialDelaySeconds = automation.InitialDelaySeconds
            },
            StorageRoots = roots.Select(r => new StorageRootAutomationSettingDto
            {
                Name = r.Name,
                RootDirectory = r.RootDirectory,
                IsOnline = pathResolver.IsRootOnline(r),
                IsReadOnly = r.ReadOnly,
                AutoTagOnImport = r.AutoTagOnImport,
                AutoPixivSyncOnImport = r.AutoPixivSyncOnImport
            }).ToList(),
            AutoTagging = new AutoTaggingSettingsDto
            {
                Enabled = autoTagging.Enabled,
                DefaultProvider = autoTagging.DefaultProvider,
                MaxTagsPerIllustration = activeMaxTags,
                UnloadAfterJob = activeUnload,
                CategoryThresholds = new Dictionary<string, float>(activeThresholds, StringComparer.OrdinalIgnoreCase),
                HttpTagger = new HttpTaggerSettingsDto
                {
                    BaseUrl = autoTagging.HttpTagger.BaseUrl,
                    AdditionalEndpoints = new List<string>(autoTagging.HttpTagger.AdditionalEndpoints),
                    TimeoutSeconds = autoTagging.HttpTagger.TimeoutSeconds,
                    ConcurrencyPerNode = autoTagging.HttpTagger.ConcurrencyPerNode,
                    BatchSize = autoTagging.HttpTagger.BatchSize,
                    PreResizeBeforeUpload = autoTagging.HttpTagger.PreResizeBeforeUpload,
                    PreResizeMaxEdge = autoTagging.HttpTagger.PreResizeMaxEdge
                },
                ExternalLlm = new ExternalLlmSettingsDto
                {
                    Enabled = autoTagging.ExternalLlm.Enabled,
                    Protocol = autoTagging.ExternalLlm.Protocol,
                    BaseUrl = autoTagging.ExternalLlm.BaseUrl,
                    Model = autoTagging.ExternalLlm.Model,
                    TimeoutSeconds = autoTagging.ExternalLlm.TimeoutSeconds
                }
            },
            Pixiv = new PixivSettingsDto
            {
                Enabled = pixiv.Enabled,
                ProxyUrl = pixiv.ProxyUrl,
                AcceptLanguage = pixiv.AcceptLanguage,
                MinDelayMs = pixiv.MinDelayMs,
                MaxDelayMs = pixiv.MaxDelayMs,
                MaxRetriesOnRateLimit = pixiv.MaxRetriesOnRateLimit,
                MaxConsecutiveFailures = pixiv.MaxConsecutiveFailures,
                DownloadAuthorAvatars = pixiv.DownloadAuthorAvatars,
                SyncTags = pixiv.SyncTags,
                CustomFilenamePatterns = new List<string>(pixiv.CustomFilenamePatterns)
            },
            System = new SystemDiagnosticsDto
            {
                AppVersion = appVersion,
                DotNetVersion = RuntimeInformation.FrameworkDescription,
                OsDescription = RuntimeInformation.OSDescription,
                EnvironmentName = env.EnvironmentName,
                MediaRoot = mediaRoot,
                DataRoot = dataRoot,
                ThumbnailRoot = thumbnailRoot,
                GlossaryDirectory = glossaryDir,
                AutoTaggingProvider = providerStatus.ProviderName,
                AutoTaggingReady = providerStatus.IsReady,
                AutoTaggingModelVersion = providerStatus.ModelVersion,
                AutoTaggingExecutionProvider = providerStatus.ExecutionProvider,
                ActiveIllustrations = activeIllustrations,
                TotalTags = totalTags,
                TotalAuthors = totalAuthors,
                TotalFiles = totalFiles,
                ActiveJobCount = activeJobCount
            }
        };
    }

    public async Task<RuntimeSettingsDto> UpdateAsync(
        UpdateRuntimeSettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        await _writeLock.WaitAsync(cancellationToken);
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var now = DateTimeOffset.UtcNow;

            if (request.Automation != null)
            {
                var normalized = new AutomationSettingsDto
                {
                    AutoImportEnabled = request.Automation.AutoImportEnabled,
                    ImportIntervalMinutes = Math.Clamp(request.Automation.ImportIntervalMinutes, 1, 1440),
                    InitialDelaySeconds = Math.Clamp(request.Automation.InitialDelaySeconds, 5, 3600)
                };
                await UpsertSettingAsync(db, AutomationKey, normalized, now, cancellationToken);
            }

            if (request.StorageRoots != null)
            {
                var managedRoots = await db.ManagedStorageRoots.ToListAsync(cancellationToken);
                foreach (var item in request.StorageRoots.Where(r => !string.IsNullOrWhiteSpace(r.Name)))
                {
                    var name = item.Name.Trim();
                    var matchedManaged = managedRoots.FirstOrDefault(m =>
                        string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase));
                    if (matchedManaged != null)
                    {
                        matchedManaged.AutoTagOnImport = item.AutoTagOnImport;
                        matchedManaged.AutoPixivSyncOnImport = item.AutoPixivSyncOnImport;
                        matchedManaged.UpdatedAt = now;
                    }
                }
            }

            if (request.AutoTagging != null)
            {
                var thresholds = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
                foreach (var (key, val) in request.AutoTagging.CategoryThresholds ?? new Dictionary<string, float>())
                {
                    if (!string.IsNullOrWhiteSpace(key) && float.IsFinite(val))
                    {
                        thresholds[key.Trim().ToLowerInvariant()] = Math.Clamp(val, 0.05f, 0.95f);
                    }
                }

                var rawHttpBase = request.AutoTagging.HttpTagger?.BaseUrl?.Trim() ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(rawHttpBase) && NormalizeEndpointUrl(rawHttpBase) is null)
                {
                    throw new ArgumentException("Primary HTTP tagger URL must start with http:// or https://.");
                }

                var normalizedPrimary = NormalizeEndpointUrl(rawHttpBase) ?? _defaultAutoTagging.HttpTagger.BaseUrl;
                var rawExtras = request.AutoTagging.HttpTagger?.AdditionalEndpoints ?? new List<string>();
                foreach (var rawExtra in rawExtras)
                {
                    if (!string.IsNullOrWhiteSpace(rawExtra) && NormalizeEndpointUrl(rawExtra) is null)
                    {
                        throw new ArgumentException($"Additional HTTP tagger URL '{rawExtra.Trim()}' must start with http:// or https://.");
                    }
                }

                var normalizedExtras = NormalizeEndpointList(rawExtras, normalizedPrimary);

                var normalized = new AutoTaggingSettingsDto
                {
                    Enabled = request.AutoTagging.Enabled,
                    DefaultProvider = _defaultAutoTagging.DefaultProvider,
                    MaxTagsPerIllustration = Math.Clamp(request.AutoTagging.MaxTagsPerIllustration, 1, 200),
                    UnloadAfterJob = request.AutoTagging.UnloadAfterJob,
                    CategoryThresholds = thresholds,
                    HttpTagger = new HttpTaggerSettingsDto
                    {
                        BaseUrl = normalizedPrimary,
                        AdditionalEndpoints = normalizedExtras,
                        TimeoutSeconds = Math.Clamp(request.AutoTagging.HttpTagger?.TimeoutSeconds ?? 120, 10, 600),
                        ConcurrencyPerNode = Math.Clamp(request.AutoTagging.HttpTagger?.ConcurrencyPerNode ?? 2, 1, 16),
                        BatchSize = Math.Clamp(request.AutoTagging.HttpTagger?.BatchSize ?? 4, 1, 32),
                        PreResizeBeforeUpload = request.AutoTagging.HttpTagger?.PreResizeBeforeUpload ?? true,
                        PreResizeMaxEdge = Math.Clamp(request.AutoTagging.HttpTagger?.PreResizeMaxEdge ?? 1008, 448, 2048)
                    },
                    ExternalLlm = new ExternalLlmSettingsDto
                    {
                        Enabled = request.AutoTagging.ExternalLlm?.Enabled ?? false,
                        Protocol = string.IsNullOrWhiteSpace(request.AutoTagging.ExternalLlm?.Protocol)
                            ? "openai"
                            : request.AutoTagging.ExternalLlm.Protocol.Trim(),
                        BaseUrl = request.AutoTagging.ExternalLlm?.BaseUrl?.Trim() ?? string.Empty,
                        Model = request.AutoTagging.ExternalLlm?.Model?.Trim() ?? string.Empty,
                        TimeoutSeconds = Math.Clamp(request.AutoTagging.ExternalLlm?.TimeoutSeconds ?? 120, 5, 600)
                    }
                };
                await UpsertSettingAsync(db, AutoTaggingKey, normalized, now, cancellationToken);
            }

            if (request.Pixiv != null)
            {
                var minDelay = Math.Clamp(request.Pixiv.MinDelayMs, 200, 60000);
                var maxDelay = Math.Clamp(request.Pixiv.MaxDelayMs, minDelay, 120000);
                var normalized = new PixivSettingsDto
                {
                    Enabled = request.Pixiv.Enabled,
                    ProxyUrl = string.IsNullOrWhiteSpace(request.Pixiv.ProxyUrl) ? null : request.Pixiv.ProxyUrl.Trim(),
                    AcceptLanguage = string.IsNullOrWhiteSpace(request.Pixiv.AcceptLanguage) ? "zh-cn" : request.Pixiv.AcceptLanguage.Trim(),
                    MinDelayMs = minDelay,
                    MaxDelayMs = maxDelay,
                    MaxRetriesOnRateLimit = Math.Clamp(request.Pixiv.MaxRetriesOnRateLimit, 0, 10),
                    MaxConsecutiveFailures = Math.Clamp(request.Pixiv.MaxConsecutiveFailures, 1, 50),
                    DownloadAuthorAvatars = request.Pixiv.DownloadAuthorAvatars,
                    SyncTags = request.Pixiv.SyncTags,
                    CustomFilenamePatterns = (request.Pixiv.CustomFilenamePatterns ?? new List<string>())
                        .Where(p => !string.IsNullOrWhiteSpace(p))
                        .Select(p => p.Trim())
                        .Distinct()
                        .ToList()
                };
                await UpsertSettingAsync(db, PixivKey, normalized, now, cancellationToken);
            }

            await db.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            _writeLock.Release();
        }

        await ReloadFromDatabaseAsync(cancellationToken);
        SignalChange();
        return await GetSettingsDtoAsync(cancellationToken);
    }

    public async Task<RuntimeSettingsDto> ResetAsync(string section, CancellationToken cancellationToken = default)
    {
        var normalizedSection = section?.Trim().ToLowerInvariant() ?? "all";
        List<string> keysToDelete = normalizedSection switch
        {
            AutomationKey => [AutomationKey],
            "storage-roots" => [],
            AutoTaggingKey => [AutoTaggingKey],
            PixivKey => [PixivKey],
            _ => [AutomationKey, AutoTaggingKey, PixivKey]
        };

        await _writeLock.WaitAsync(cancellationToken);
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var hasChanges = false;

            if (keysToDelete.Count > 0)
            {
                var existing = await db.AppSettings
                    .Where(s => keysToDelete.Contains(s.Key))
                    .ToListAsync(cancellationToken);

                if (existing.Count > 0)
                {
                    db.AppSettings.RemoveRange(existing);
                    hasChanges = true;
                }
            }

            if (normalizedSection is "storage-roots" or "all")
            {
                var now = DateTimeOffset.UtcNow;
                var managedRoots = await db.ManagedStorageRoots.ToListAsync(cancellationToken);
                foreach (var root in managedRoots)
                {
                    if (root.AutoTagOnImport || root.AutoPixivSyncOnImport)
                    {
                        root.AutoTagOnImport = false;
                        root.AutoPixivSyncOnImport = false;
                        root.UpdatedAt = now;
                        hasChanges = true;
                    }
                }
            }

            if (hasChanges)
            {
                await db.SaveChangesAsync(cancellationToken);
            }
        }
        finally
        {
            _writeLock.Release();
        }

        await ReloadFromDatabaseAsync(cancellationToken);
        SignalChange();
        return await GetSettingsDtoAsync(cancellationToken);
    }

    private void EnsureInitializedSync()
    {
        if (_initialized)
        {
            return;
        }

        try
        {
            ReloadFromDatabaseAsync(CancellationToken.None).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "RuntimeSettingsService lazy initialization skipped.");
        }
    }

    private async Task ReloadFromDatabaseAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var rows = await db.AppSettings
                .AsNoTracking()
                .ToListAsync(cancellationToken);

            AutomationSettingsDto? automation = null;
            AutoTaggingSettingsDto? autoTagging = null;
            PixivSettingsDto? pixiv = null;

            foreach (var row in rows)
            {
                try
                {
                    switch (row.Key)
                    {
                        case AutomationKey:
                            automation = JsonSerializer.Deserialize<AutomationSettingsDto>(row.ValueJson, JsonOptions);
                            break;
                        case AutoTaggingKey:
                            autoTagging = JsonSerializer.Deserialize<AutoTaggingSettingsDto>(row.ValueJson, JsonOptions);
                            break;
                        case PixivKey:
                            pixiv = JsonSerializer.Deserialize<PixivSettingsDto>(row.ValueJson, JsonOptions);
                            break;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to deserialize runtime setting '{Key}'.", row.Key);
                }
            }

            _snapshot = new SettingsSnapshot(automation, autoTagging, pixiv);
            _initialized = true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not load runtime settings from database; using configured defaults.");
        }
    }

    private static async Task UpsertSettingAsync<T>(
        AppDbContext db,
        string key,
        T value,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize(value, JsonOptions);
        var existing = await db.AppSettings.FirstOrDefaultAsync(s => s.Key == key, cancellationToken);
        if (existing == null)
        {
            db.AppSettings.Add(new AppSetting
            {
                Key = key,
                ValueJson = json,
                UpdatedAt = now
            });
        }
        else
        {
            existing.ValueJson = json;
            existing.UpdatedAt = now;
        }
    }

    private void SignalChange()
    {
        CancellationTokenSource oldCts;
        lock (_cacheLock)
        {
            oldCts = _changeCts;
            _changeCts = new CancellationTokenSource();
        }

        try
        {
            oldCts.Cancel();
        }
        finally
        {
            oldCts.Dispose();
        }
    }

    private static string? NormalizeEndpointUrl(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var trimmed = raw.Trim().TrimEnd('/');
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)) return null;
        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
        return trimmed;
    }

    private static List<string> NormalizeEndpointList(IEnumerable<string>? rawList, string? primaryUrl)
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(primaryUrl))
        {
            seen.Add(primaryUrl.Trim().TrimEnd('/'));
        }

        if (rawList == null) return result;

        foreach (var raw in rawList)
        {
            var normalized = NormalizeEndpointUrl(raw);
            if (normalized != null && seen.Add(normalized))
            {
                result.Add(normalized);
            }
        }

        return result;
    }

    private sealed record SettingsSnapshot(
        AutomationSettingsDto? Automation,
        AutoTaggingSettingsDto? AutoTagging,
        PixivSettingsDto? Pixiv)
    {
        public static readonly SettingsSnapshot Empty = new(null, null, null);
    }
}
