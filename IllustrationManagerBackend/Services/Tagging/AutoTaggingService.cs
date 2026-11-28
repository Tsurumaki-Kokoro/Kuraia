using IllustrationManagerBackend.Application.Initialization;
using IllustrationManagerBackend.Application.Tagging;
using IllustrationManagerBackend.Configuration;
using IllustrationManagerBackend.Domain;
using IllustrationManagerBackend.Infrastructure.Persistence;
using IllustrationManagerBackend.Services.Initialization;
using IllustrationManagerBackend.Services.Jobs;
using IllustrationManagerBackend.Services.Paths;
using IllustrationManagerBackend.Services.Settings;
using IllustrationManagerBackend.Services.Tags;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IllustrationManagerBackend.Services.Tagging;

public sealed class AutoTaggingService : IAutoTaggingService
{
    private const int MaxRecordedErrors = 50;

    private readonly AppDbContext _dbContext;
    private readonly IAutoTaggerProviderResolver _providerResolver;
    private readonly IStoragePathResolver _storagePathResolver;
    private readonly ITagGlossaryService _glossaryService;
    private readonly IRuntimeSettingsService _runtimeSettings;
    private readonly IInitializationReconciler _initReconciler;
    private readonly ILogger<AutoTaggingService> _logger;

    public AutoTaggingService(
        AppDbContext dbContext,
        IAutoTaggerProviderResolver providerResolver,
        IStoragePathResolver storagePathResolver,
        ITagGlossaryService glossaryService,
        IRuntimeSettingsService runtimeSettings,
        IInitializationReconciler initReconciler,
        ILogger<AutoTaggingService> logger)
    {
        _dbContext = dbContext;
        _providerResolver = providerResolver;
        _storagePathResolver = storagePathResolver;
        _glossaryService = glossaryService;
        _runtimeSettings = runtimeSettings;
        _initReconciler = initReconciler;
        _logger = logger;
    }

    public async Task<AutoTaggingStatusDto> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        var options = _runtimeSettings.GetEffectiveAutoTagging();
        var provider = _providerResolver.Resolve();
        var status = await provider.GetStatusAsync(cancellationToken);

        var activeCount = await _dbContext.Illustrations
            .LongCountAsync(i => !i.IsDeleted, cancellationToken);

        var untaggedCount = await _dbContext.Illustrations
            .LongCountAsync(i => !i.IsDeleted && !i.IllustrationTags.Any(it => !it.IsRejected), cancellationToken);

        var pendingAutoTagCount = await _dbContext.Illustrations
            .LongCountAsync(i =>
                !i.IsDeleted &&
                !i.InferenceLogs.Any(l =>
                    l.Provider == provider.ProviderName &&
                    l.ModelVersion == provider.ModelVersion &&
                    l.Status == "succeeded"),
                cancellationToken);

        var isHttp = string.Equals(provider.ProviderName, HttpAutoTaggerProvider.Name, StringComparison.OrdinalIgnoreCase);
        var maxTags = isHttp ? options.HttpTagger.MaxTagsPerIllustration : options.PixaiOnnx.MaxTagsPerIllustration;
        var thresholds = isHttp ? options.HttpTagger.CategoryThresholds : options.PixaiOnnx.CategoryThresholds;

        return new AutoTaggingStatusDto
        {
            Enabled = options.Enabled,
            ProviderName = status.ProviderName,
            ModelVersion = status.ModelVersion,
            IsReady = status.IsReady,
            Reason = status.Reason,
            ModelPath = status.ModelPath,
            ExecutionProvider = status.ExecutionProvider,
            MaxTagsPerIllustration = maxTags,
            CategoryThresholds = new Dictionary<string, float>(thresholds, StringComparer.OrdinalIgnoreCase),
            ActiveIllustrations = activeCount,
            PendingAutoTagCount = pendingAutoTagCount,
            UntaggedCount = untaggedCount,
            ExternalLlmEnabled = options.ExternalLlm.Enabled,
            ExternalLlmProtocol = options.ExternalLlm.Protocol,
            ExternalLlmBaseUrl = string.IsNullOrWhiteSpace(options.ExternalLlm.BaseUrl) ? null : options.ExternalLlm.BaseUrl,
            ExternalLlmModel = string.IsNullOrWhiteSpace(options.ExternalLlm.Model) ? null : options.ExternalLlm.Model
        };
    }

    public async Task<AutoTaggingJobResultDto> RunTaggingAsync(
        RunAutoTaggingJobRequest request,
        IJobProgressReporter? progressReporter = null,
        CancellationToken cancellationToken = default)
    {
        var provider = _providerResolver.Resolve(request.Provider);
        var status = await provider.GetStatusAsync(cancellationToken);
        if (!status.IsReady)
        {
            throw new InvalidOperationException(status.Reason ?? $"Provider '{provider.ProviderName}' is not ready.");
        }

        var result = new AutoTaggingJobResultDto
        {
            ProviderName = provider.ProviderName,
            ModelVersion = provider.ModelVersion
        };

        var query = _dbContext.Illustrations
            .AsNoTracking()
            .Where(i => !i.IsDeleted && i.Files.Any(f => !f.IsMissing));

        if (request.IllustrationIds is { Count: > 0 })
        {
            var targetIds = request.IllustrationIds.Distinct().ToList();
            query = query.Where(i => targetIds.Contains(i.Id));
        }
        else
        {
            if (!request.ForceRetag)
            {
                var pName = provider.ProviderName;
                var mVer = provider.ModelVersion;
                if (request.RetryFailed)
                {
                    query = query.Where(i => !i.InferenceLogs.Any(l =>
                        l.Provider == pName &&
                        l.ModelVersion == mVer &&
                        l.Status == "succeeded"));
                }
                else
                {
                    query = query.Where(i => !i.InferenceLogs.Any(l =>
                        l.Provider == pName &&
                        l.ModelVersion == mVer &&
                        (l.Status == "succeeded" || l.Status == "failed")));
                }
            }

            if (request.OnlyUntagged)
            {
                query = query.Where(i => !i.IllustrationTags.Any(it => !it.IsRejected));
            }
        }

        query = query.OrderByDescending(i => i.CreatedAt);
        if (request.MaxItems is > 0 && request.IllustrationIds is not { Count: > 0 })
        {
            query = query.Take(request.MaxItems.Value);
        }

        var candidates = await query
            .Select(i => new CandidateItem(
                i.Id,
                i.Source,
                i.Files
                    .Where(f => !f.IsMissing)
                    .OrderBy(f => f.LastModified)
                    .Select(f => new CandidateFile(f.RootName, f.FilePath))
                    .FirstOrDefault()))
            .ToListAsync(cancellationToken);

        result.TotalCandidates = candidates.Count;

        if (progressReporter != null)
        {
            await progressReporter.ReportAsync(
                new JobProgressSnapshot(candidates.Count, 0, 0, 0, 0, null),
                force: true,
                cancellationToken);
        }

        if (candidates.Count == 0)
        {
            return result;
        }

        var tagCache = await _dbContext.Tags
            .AsNoTracking()
            .Select(t => new { t.NormalizedName, t.Id, t.Category })
            .ToDictionaryAsync(t => t.NormalizedName, t => new CachedTagInfo(t.Id, t.Category), cancellationToken);

        try
        {
            for (var idx = 0; idx < candidates.Count; idx++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var candidate = candidates[idx];
                var fileLabel = candidate.MainFile?.FilePath ?? candidate.IllustrationId.ToString();

                try
                {
                    if (candidate.MainFile == null)
                    {
                        result.SkippedIllustrations++;
                        await _initReconciler.ReconcileItemAsync(
                            request.InitializationRunId,
                            candidate.IllustrationId,
                            InitializationTracks.Onnx,
                            InitializationItemStatuses.Skipped,
                            "No non-missing image file found.",
                            incrementAttempt: true,
                            cancellationToken);
                        continue;
                    }

                    var rootName = !string.IsNullOrWhiteSpace(candidate.MainFile.RootName)
                        ? candidate.MainFile.RootName
                        : candidate.FallbackSource;

                    var physicalPath = _storagePathResolver.ResolvePhysicalFilePath(
                        candidate.MainFile.FilePath,
                        rootName,
                        fallbackToOtherRoots: true);

                    if (string.IsNullOrWhiteSpace(physicalPath) || !File.Exists(physicalPath))
                    {
                        result.SkippedIllustrations++;
                        await _initReconciler.ReconcileItemAsync(
                            request.InitializationRunId,
                            candidate.IllustrationId,
                            InitializationTracks.Onnx,
                            InitializationItemStatuses.Skipped,
                            "Image file not found on disk.",
                            incrementAttempt: true,
                            cancellationToken);
                        continue;
                    }

                    var prediction = await provider.PredictAsync(
                        new AutoTaggingInput(
                            candidate.IllustrationId,
                            physicalPath,
                            0.30f,
                            request.CategoryThresholds,
                            request.MaxTagsPerIllustration),
                        cancellationToken);

                    await ApplyPredictionAsync(
                        candidate.IllustrationId,
                        provider.ProviderName,
                        provider.ModelVersion,
                        prediction,
                        tagCache,
                        result,
                        cancellationToken);

                    result.TaggedIllustrations++;
                    await _initReconciler.ReconcileItemAsync(
                        request.InitializationRunId,
                        candidate.IllustrationId,
                        InitializationTracks.Onnx,
                        InitializationItemStatuses.Succeeded,
                        null,
                        incrementAttempt: true,
                        cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Auto-tagging failed for illustration {IllustrationId} ({FilePath})", candidate.IllustrationId, fileLabel);
                    result.FailedIllustrations++;

                    if (result.Errors.Count < MaxRecordedErrors)
                    {
                        result.Errors.Add(new AutoTaggingFileError
                        {
                            IllustrationId = candidate.IllustrationId,
                            FilePath = fileLabel,
                            Reason = ex.Message
                        });
                    }

                    await RecordInferenceFailureAsync(
                        candidate.IllustrationId,
                        provider.ProviderName,
                        provider.ModelVersion,
                        ex.Message,
                        cancellationToken);

                    await _initReconciler.ReconcileItemAsync(
                        request.InitializationRunId,
                        candidate.IllustrationId,
                        InitializationTracks.Onnx,
                        InitializationItemStatuses.Failed,
                        ex.Message,
                        incrementAttempt: true,
                        cancellationToken);
                }
                finally
                {
                    _dbContext.ChangeTracker.Clear();
                    result.ProcessedIllustrations = idx + 1;
                    if (progressReporter != null)
                    {
                        await progressReporter.ReportAsync(
                            new JobProgressSnapshot(
                                candidates.Count,
                                result.ProcessedIllustrations,
                                result.TaggedIllustrations,
                                result.FailedIllustrations,
                                result.SkippedIllustrations,
                                fileLabel),
                            force: false,
                            cancellationToken);
                    }
                }
            }
        }
        finally
        {
            _dbContext.ChangeTracker.Clear();
            var options = _runtimeSettings.GetEffectiveAutoTagging();
            var isHttp = string.Equals(provider.ProviderName, HttpAutoTaggerProvider.Name, StringComparison.OrdinalIgnoreCase);
            var shouldUnload = isHttp ? options.HttpTagger.UnloadAfterJob : options.PixaiOnnx.UnloadAfterJob;
            if (shouldUnload)
            {
                await provider.ReleaseResourcesAsync(CancellationToken.None);
            }
        }

        if (progressReporter != null)
        {
            await progressReporter.ReportAsync(
                new JobProgressSnapshot(
                    candidates.Count,
                    result.ProcessedIllustrations,
                    result.TaggedIllustrations,
                    result.FailedIllustrations,
                    result.SkippedIllustrations,
                    null),
                force: true,
                cancellationToken);
        }

        return result;
    }

    private async Task ApplyPredictionAsync(
        Guid illustrationId,
        string providerName,
        string modelVersion,
        AutoTaggingOutput prediction,
        Dictionary<string, CachedTagInfo> tagCache,
        AutoTaggingJobResultDto result,
        CancellationToken cancellationToken)
    {
        var illustration = await _dbContext.Illustrations
            .Include(i => i.IllustrationTags)
            .FirstOrDefaultAsync(i => i.Id == illustrationId, cancellationToken);

        if (illustration == null || illustration.IsDeleted)
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        var existingJoinMap = illustration.IllustrationTags.ToDictionary(it => it.TagId);

        foreach (var predicted in prediction.Tags)
        {
            var trimmedName = predicted.Name.Trim();
            if (string.IsNullOrEmpty(trimmedName))
            {
                continue;
            }

            var normalizedName = trimmedName.ToLowerInvariant();
            Guid tagId;
            if (!tagCache.TryGetValue(normalizedName, out var cachedTag))
            {
                var newTag = new Tag
                {
                    Id = Guid.NewGuid(),
                    Name = trimmedName,
                    NormalizedName = normalizedName,
                    Category = predicted.Category,
                    DisplayNamesJson = _glossaryService.EnrichDisplayNamesJson(trimmedName)
                };
                _dbContext.Tags.Add(newTag);
                cachedTag = new CachedTagInfo(newTag.Id, newTag.Category);
                tagCache[normalizedName] = cachedTag;
                result.NewTagsCreated++;
                tagId = newTag.Id;
            }
            else
            {
                tagId = cachedTag.Id;
                if (string.IsNullOrWhiteSpace(cachedTag.Category) && !string.IsNullOrWhiteSpace(predicted.Category))
                {
                    await _dbContext.Tags
                        .Where(t => t.Id == tagId && t.Category == null)
                        .ExecuteUpdateAsync(setters => setters.SetProperty(t => t.Category, predicted.Category), cancellationToken);
                    tagCache[normalizedName] = cachedTag with { Category = predicted.Category };
                }
            }

            if (existingJoinMap.TryGetValue(tagId, out var existingJoin))
            {
                // 严格保护用户手动移除的 AI 标签与人工/Pixiv 标签
                if (existingJoin.IsRejected)
                {
                    continue;
                }

                if (!string.Equals(existingJoin.Source, "ai", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                existingJoin.Provider = providerName;
                existingJoin.ModelVersion = modelVersion;
                existingJoin.Confidence = predicted.Confidence;
                result.TagLinksUpdated++;
            }
            else
            {
                var newJoin = new IllustrationTag
                {
                    IllustrationId = illustration.Id,
                    TagId = tagId,
                    Source = "ai",
                    Provider = providerName,
                    ModelVersion = modelVersion,
                    Confidence = predicted.Confidence,
                    IsRejected = false,
                    CreatedAt = now
                };
                _dbContext.IllustrationTags.Add(newJoin);
                existingJoinMap[tagId] = newJoin;
                result.TagLinksAdded++;
            }
        }

        if (!string.IsNullOrWhiteSpace(prediction.Rating))
        {
            illustration.Rating = prediction.Rating;
        }

        illustration.AutoTaggedAt = now;
        illustration.UpdatedAt = now;

        await UpsertInferenceLogAsync(illustrationId, providerName, modelVersion, "succeeded", null, now, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task RecordInferenceFailureAsync(
        Guid illustrationId,
        string providerName,
        string modelVersion,
        string errorMessage,
        CancellationToken cancellationToken)
    {
        try
        {
            await UpsertInferenceLogAsync(
                illustrationId,
                providerName,
                modelVersion,
                "failed",
                errorMessage,
                DateTimeOffset.UtcNow,
                cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // Ignore secondary failure logging error
        }
    }

    private async Task UpsertInferenceLogAsync(
        Guid illustrationId,
        string providerName,
        string modelVersion,
        string status,
        string? errorMessage,
        DateTimeOffset processedAt,
        CancellationToken cancellationToken)
    {
        var log = await _dbContext.IllustrationInferenceLogs
            .FirstOrDefaultAsync(l =>
                l.IllustrationId == illustrationId &&
                l.Provider == providerName &&
                l.ModelVersion == modelVersion,
                cancellationToken);

        if (log == null)
        {
            _dbContext.IllustrationInferenceLogs.Add(new IllustrationInferenceLog
            {
                Id = Guid.NewGuid(),
                IllustrationId = illustrationId,
                Provider = providerName,
                ModelVersion = modelVersion,
                Status = status,
                ProcessedAt = processedAt,
                ErrorMessage = errorMessage
            });
        }
        else
        {
            log.Status = status;
            log.ProcessedAt = processedAt;
            log.ErrorMessage = errorMessage;
        }
    }

    private sealed record CachedTagInfo(Guid Id, string? Category);
    private sealed record CandidateFile(string RootName, string FilePath);
    private sealed record CandidateItem(Guid IllustrationId, string? FallbackSource, CandidateFile? MainFile);
}
