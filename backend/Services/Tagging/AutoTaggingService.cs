using System.Collections.Concurrent;
using System.Threading.Channels;
using Kuraia.Backend.Application.Initialization;
using Kuraia.Backend.Application.Tagging;
using Kuraia.Backend.Configuration;
using Kuraia.Backend.Domain;
using Kuraia.Backend.Infrastructure.Persistence;
using Kuraia.Backend.Services.Initialization;
using Kuraia.Backend.Services.Jobs;
using Kuraia.Backend.Services.Paths;
using Kuraia.Backend.Services.Settings;
using Kuraia.Backend.Services.Tags;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Kuraia.Backend.Services.Tagging;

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
        List<AutoTaggerNodeStatusDto> nodes = new();
        AutoTaggerProviderStatus status;

        if (provider is IMultiNodeAutoTaggerProvider multiNode)
        {
            nodes = (await multiNode.GetNodeStatusesAsync(cancellationToken)).ToList();
            status = multiNode.BuildAggregateStatus(nodes);
        }
        else
        {
            status = await provider.GetStatusAsync(cancellationToken);
        }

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
            Nodes = nodes,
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
            if (provider is IMultiNodeAutoTaggerProvider multiNode)
            {
                await RunMultiNodeTaggingAsync(
                    multiNode,
                    candidates,
                    request,
                    tagCache,
                    result,
                    progressReporter,
                    cancellationToken);
            }
            else
            {
                await RunSequentialTaggingAsync(
                    provider,
                    candidates,
                    request,
                    tagCache,
                    result,
                    progressReporter,
                    cancellationToken);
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

    private async Task RunSequentialTaggingAsync(
        IAutoTaggerProvider provider,
        List<CandidateItem> candidates,
        RunAutoTaggingJobRequest request,
        Dictionary<string, CachedTagInfo> tagCache,
        AutoTaggingJobResultDto result,
        IJobProgressReporter? progressReporter,
        CancellationToken cancellationToken)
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

    private async Task RunMultiNodeTaggingAsync(
        IMultiNodeAutoTaggerProvider provider,
        List<CandidateItem> candidates,
        RunAutoTaggingJobRequest request,
        Dictionary<string, CachedTagInfo> tagCache,
        AutoTaggingJobResultDto result,
        IJobProgressReporter? progressReporter,
        CancellationToken cancellationToken)
    {
        var nodes = await provider.GetNodeStatusesAsync(cancellationToken);
        var healthyNodes = nodes.Where(n => n.IsReady).ToList();
        if (healthyNodes.Count == 0)
        {
            throw new InvalidOperationException(provider.BuildAggregateStatus(nodes).Reason ?? "No healthy HTTP tagger nodes available.");
        }

        var workQueue = new ConcurrentQueue<TaggingWorkItem>();
        foreach (var candidate in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var fileLabel = candidate.MainFile?.FilePath ?? candidate.IllustrationId.ToString();
            if (candidate.MainFile == null)
            {
                result.SkippedIllustrations++;
                result.ProcessedIllustrations++;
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
                result.ProcessedIllustrations++;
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

            workQueue.Enqueue(new TaggingWorkItem(candidate.IllustrationId, physicalPath, fileLabel, 0));
        }

        if (workQueue.IsEmpty)
        {
            return;
        }

        var httpOpts = _runtimeSettings.GetEffectiveAutoTagging().HttpTagger;
        var concurrencyPerNode = Math.Clamp(httpOpts.ConcurrencyPerNode, 1, 16);
        var batchSize = Math.Clamp(httpOpts.BatchSize, 1, 32);

        var resultsChannel = Channel.CreateBounded<TaggingWorkResult>(
            new BoundedChannelOptions(Math.Max(16, healthyNodes.Count * concurrencyPerNode * batchSize * 2))
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleReader = true,
                SingleWriter = false
            });

        var deadNodes = new ConcurrentDictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        int aliveNodes = healthyNodes.Count;
        int inFlight = 0;

        async Task RunWorkerAsync(string nodeUrl)
        {
            while (!cancellationToken.IsCancellationRequested && !deadNodes.ContainsKey(nodeUrl))
            {
                var batch = new List<TaggingWorkItem>(batchSize);
                while (batch.Count < batchSize && workQueue.TryDequeue(out var item))
                {
                    batch.Add(item);
                }

                if (batch.Count > 0)
                {
                    Interlocked.Add(ref inFlight, batch.Count);
                    try
                    {
                        if (batch.Count == 1)
                        {
                            var single = batch[0];
                            var prediction = await provider.PredictOnNodeAsync(
                                nodeUrl,
                                new AutoTaggingInput(
                                    single.IllustrationId,
                                    single.PhysicalPath,
                                    0.30f,
                                    request.CategoryThresholds,
                                    request.MaxTagsPerIllustration),
                                cancellationToken);

                            await resultsChannel.Writer.WriteAsync(
                                new TaggingWorkResult(single.IllustrationId, single.FileLabel, prediction, null),
                                cancellationToken);
                        }
                        else
                        {
                            var batchInputs = batch
                                .Select(b => new AutoTaggingInput(
                                    b.IllustrationId,
                                    b.PhysicalPath,
                                    0.30f,
                                    request.CategoryThresholds,
                                    request.MaxTagsPerIllustration))
                                .ToList();

                            var batchResults = await provider.PredictBatchOnNodeAsync(nodeUrl, batchInputs, cancellationToken);
                            for (var i = 0; i < batch.Count; i++)
                            {
                                var workItem = batch[i];
                                if (i < batchResults.Count && batchResults[i].Output != null)
                                {
                                    await resultsChannel.Writer.WriteAsync(
                                        new TaggingWorkResult(workItem.IllustrationId, workItem.FileLabel, batchResults[i].Output, null),
                                        cancellationToken);
                                }
                                else
                                {
                                    var err = i < batchResults.Count ? batchResults[i].ErrorMessage : "Missing batch result.";
                                    await resultsChannel.Writer.WriteAsync(
                                        new TaggingWorkResult(workItem.IllustrationId, workItem.FileLabel, null, err ?? "Tagging failed."),
                                        cancellationToken);
                                }
                            }
                        }

                        Interlocked.Add(ref inFlight, -batch.Count);
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        Interlocked.Add(ref inFlight, -batch.Count);
                        throw;
                    }
                    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
                    {
                        if (deadNodes.TryAdd(nodeUrl, true))
                        {
                            Interlocked.Decrement(ref aliveNodes);
                        }

                        var remainingAlive = Volatile.Read(ref aliveNodes);
                        if (remainingAlive > 0)
                        {
                            var requeuedCount = 0;
                            foreach (var item in batch)
                            {
                                if (item.Attempt < 1)
                                {
                                    workQueue.Enqueue(item with { Attempt = item.Attempt + 1 });
                                    requeuedCount++;
                                }
                                else
                                {
                                    await resultsChannel.Writer.WriteAsync(
                                        new TaggingWorkResult(item.IllustrationId, item.FileLabel, null, ex.Message),
                                        cancellationToken);
                                }
                            }

                            _logger.LogWarning(
                                ex,
                                "Tagger worker node {NodeUrl} became unreachable; re-queued {RequeuedCount} item(s) to remaining {Remaining} node(s).",
                                nodeUrl,
                                requeuedCount,
                                remainingAlive);

                            Interlocked.Add(ref inFlight, -batch.Count);
                            break;
                        }

                        foreach (var item in batch)
                        {
                            await resultsChannel.Writer.WriteAsync(
                                new TaggingWorkResult(item.IllustrationId, item.FileLabel, null, ex.Message),
                                cancellationToken);
                        }

                        while (workQueue.TryDequeue(out var orphan))
                        {
                            await resultsChannel.Writer.WriteAsync(
                                new TaggingWorkResult(orphan.IllustrationId, orphan.FileLabel, null, "All tagger worker nodes became unreachable."),
                                cancellationToken);
                        }

                        Interlocked.Add(ref inFlight, -batch.Count);
                        break;
                    }
                    catch (Exception ex)
                    {
                        foreach (var item in batch)
                        {
                            await resultsChannel.Writer.WriteAsync(
                                new TaggingWorkResult(item.IllustrationId, item.FileLabel, null, ex.Message),
                                cancellationToken);
                        }
                        Interlocked.Add(ref inFlight, -batch.Count);
                    }
                }
                else
                {
                    if (Volatile.Read(ref inFlight) == 0)
                    {
                        break;
                    }
                    await Task.Delay(50, cancellationToken);
                }
            }
        }

        async Task RunAllWorkersAsync()
        {
            try
            {
                var workerTasks = healthyNodes
                    .SelectMany(n => Enumerable.Range(0, concurrencyPerNode).Select(_ => RunWorkerAsync(n.BaseUrl)))
                    .ToList();
                await Task.WhenAll(workerTasks);
            }
            finally
            {
                resultsChannel.Writer.TryComplete();
            }
        }

        async Task ConsumeResultsAsync()
        {
            await foreach (var workResult in resultsChannel.Reader.ReadAllAsync(cancellationToken))
            {
                try
                {
                    if (workResult.Prediction != null)
                    {
                        await ApplyPredictionAsync(
                            workResult.IllustrationId,
                            provider.ProviderName,
                            provider.ModelVersion,
                            workResult.Prediction,
                            tagCache,
                            result,
                            cancellationToken);

                        result.TaggedIllustrations++;
                        await _initReconciler.ReconcileItemAsync(
                            request.InitializationRunId,
                            workResult.IllustrationId,
                            InitializationTracks.Onnx,
                            InitializationItemStatuses.Succeeded,
                            null,
                            incrementAttempt: true,
                            cancellationToken);
                    }
                    else
                    {
                        var reason = workResult.ErrorMessage ?? "Auto-tagging failed.";
                        _logger.LogWarning("Auto-tagging failed for illustration {IllustrationId} ({FilePath}): {Reason}", workResult.IllustrationId, workResult.FileLabel, reason);
                        result.FailedIllustrations++;

                        if (result.Errors.Count < MaxRecordedErrors)
                        {
                            result.Errors.Add(new AutoTaggingFileError
                            {
                                IllustrationId = workResult.IllustrationId,
                                FilePath = workResult.FileLabel,
                                Reason = reason
                            });
                        }

                        await RecordInferenceFailureAsync(
                            workResult.IllustrationId,
                            provider.ProviderName,
                            provider.ModelVersion,
                            reason,
                            cancellationToken);

                        await _initReconciler.ReconcileItemAsync(
                            request.InitializationRunId,
                            workResult.IllustrationId,
                            InitializationTracks.Onnx,
                            InitializationItemStatuses.Failed,
                            reason,
                            incrementAttempt: true,
                            cancellationToken);
                    }
                }
                finally
                {
                    _dbContext.ChangeTracker.Clear();
                    result.ProcessedIllustrations++;
                    if (progressReporter != null)
                    {
                        await progressReporter.ReportAsync(
                            new JobProgressSnapshot(
                                candidates.Count,
                                result.ProcessedIllustrations,
                                result.TaggedIllustrations,
                                result.FailedIllustrations,
                                result.SkippedIllustrations,
                                workResult.FileLabel),
                            force: false,
                            cancellationToken);
                    }
                }
            }
        }

        await Task.WhenAll(RunAllWorkersAsync(), ConsumeResultsAsync());
    }

    private sealed record CachedTagInfo(Guid Id, string? Category);
    private sealed record CandidateFile(string RootName, string FilePath);
    private sealed record CandidateItem(Guid IllustrationId, string? FallbackSource, CandidateFile? MainFile);
    private sealed record TaggingWorkItem(Guid IllustrationId, string PhysicalPath, string FileLabel, int Attempt);
    private sealed record TaggingWorkResult(Guid IllustrationId, string FileLabel, AutoTaggingOutput? Prediction, string? ErrorMessage);
}
