using System.Text.Json;
using IllustrationManagerBackend.Application.Import;
using IllustrationManagerBackend.Application.Jobs;
using IllustrationManagerBackend.Application.Pixiv;
using IllustrationManagerBackend.Application.Tagging;
using IllustrationManagerBackend.Infrastructure.Persistence;
using IllustrationManagerBackend.Services.Duplicates;
using IllustrationManagerBackend.Services.Initialization;
using IllustrationManagerBackend.Services.Paths;
using IllustrationManagerBackend.Services.Pixiv;
using IllustrationManagerBackend.Services.Storage;
using IllustrationManagerBackend.Services.Tagging;
using Microsoft.EntityFrameworkCore;

namespace IllustrationManagerBackend.Services.Jobs;

/// <summary>
/// 持久化后台任务执行器：启动自愈、按资源分槽并发执行、单条错误隔离。
/// </summary>
public sealed class BackgroundJobWorkerService : BackgroundService
{
    private const int MaxIncrementalPostImportCount = 200;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly BackgroundJobCoordinator _coordinator;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly InitializationSignal _initSignal;
    private readonly ILogger<BackgroundJobWorkerService> _logger;

    public BackgroundJobWorkerService(
        BackgroundJobCoordinator coordinator,
        IServiceScopeFactory scopeFactory,
        InitializationSignal initSignal,
        ILogger<BackgroundJobWorkerService> logger)
    {
        _coordinator = coordinator;
        _scopeFactory = scopeFactory;
        _initSignal = initSignal;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RecoverInterruptedJobsAsync(stoppingToken);

        var slots = new[]
        {
            RunSlotLoopAsync(JobResourceSlot.LocalIo, stoppingToken),
            RunSlotLoopAsync(JobResourceSlot.AiInference, stoppingToken),
            RunSlotLoopAsync(JobResourceSlot.ExternalSync, stoppingToken)
        };

        await Task.WhenAll(slots);
    }

    private async Task RecoverInterruptedJobsAsync(CancellationToken stoppingToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var now = DateTimeOffset.UtcNow;

            var staleRunning = await db.BackgroundJobs
                .Where(j => j.Status == BackgroundJobStatuses.Running)
                .ToListAsync(stoppingToken);

            foreach (var job in staleRunning)
            {
                job.Status = BackgroundJobStatuses.Failed;
                job.CompletedAt = now;
                job.UpdatedAt = now;
                job.ErrorMessage = "Interrupted by server restart.";
            }

            if (staleRunning.Count > 0)
            {
                await db.SaveChangesAsync(stoppingToken);
                _logger.LogWarning("Marked {Count} interrupted background jobs as failed after restart.", staleRunning.Count);
            }

            var queuedJobs = await db.BackgroundJobs
                .AsNoTracking()
                .Where(j => j.Status == BackgroundJobStatuses.Queued)
                .OrderBy(j => j.QueuedAt)
                .Select(j => new { j.Id, j.JobType })
                .ToListAsync(stoppingToken);

            foreach (var job in queuedJobs)
            {
                _coordinator.Enqueue(job.Id, job.JobType);
            }
        }
        catch (OperationCanceledException)
        {
            // Host is shutting down
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to recover background jobs on startup.");
        }
    }

    private async Task RunSlotLoopAsync(JobResourceSlot slot, CancellationToken stoppingToken)
    {
        var reader = _coordinator.GetReader(slot);
        await foreach (var jobId in reader.ReadAllAsync(stoppingToken))
        {
            await ProcessJobAsync(jobId, stoppingToken);
        }
    }

    private async Task ProcessJobAsync(Guid jobId, CancellationToken stoppingToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var job = await db.BackgroundJobs.FirstOrDefaultAsync(j => j.Id == jobId, stoppingToken);

        if (job is null || job.Status != BackgroundJobStatuses.Queued)
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        job.Status = BackgroundJobStatuses.Running;
        job.StartedAt = now;
        job.UpdatedAt = now;
        await db.SaveChangesAsync(stoppingToken);

        using var jobCts = _coordinator.RegisterRunning(jobId, stoppingToken);
        var reporter = new ThrottledJobProgressReporter(jobId, _scopeFactory);

        try
        {
            switch (job.JobType)
            {
                case BackgroundJobTypes.Import:
                {
                    var importService = scope.ServiceProvider.GetRequiredService<IllustrationImportService>();
                    var importReq = string.IsNullOrWhiteSpace(job.PayloadJson)
                        ? null
                        : JsonSerializer.Deserialize<RunImportJobRequest>(job.PayloadJson, JsonOptions);
                    var result = await importService.ImportAllAsync(importReq?.TargetRoots, reporter, jobCts.Token);

                    await EnqueuePostImportJobsAsync(scope.ServiceProvider, result, jobCts.Token);

                    var succeeded = result.NewFiles + result.UpdatedFiles;
                    var total = succeeded + result.SkippedExisting + result.FailedFiles;
                    var samples = result.Errors
                        .Select(e => new BackgroundJobErrorSample { ItemKey = e.FilePath, Reason = e.Reason })
                        .ToList();

                    await CompleteJobAsync(
                        db,
                        jobId,
                        result.FailedFiles > 0 ? BackgroundJobStatuses.CompletedWithErrors : BackgroundJobStatuses.Completed,
                        total,
                        total,
                        succeeded,
                        result.FailedFiles,
                        result.SkippedExisting,
                        JsonSerializer.Serialize(result, JsonOptions),
                        samples.Count > 0 ? JsonSerializer.Serialize(samples, JsonOptions) : null,
                        null,
                        stoppingToken);
                    break;
                }

                case BackgroundJobTypes.MissingScan:
                {
                    var storageService = scope.ServiceProvider.GetRequiredService<IStorageService>();
                    var result = await storageService.ScanMissingFilesAsync(reporter, jobCts.Token);

                    await CompleteJobAsync(
                        db,
                        jobId,
                        BackgroundJobStatuses.Completed,
                        result.TotalScanned,
                        result.TotalScanned,
                        result.TotalScanned,
                        0,
                        0,
                        JsonSerializer.Serialize(result, JsonOptions),
                        null,
                        null,
                        stoppingToken);
                    break;
                }

                case BackgroundJobTypes.DuplicateScan:
                {
                    var duplicateService = scope.ServiceProvider.GetRequiredService<IDuplicateService>();
                    var result = await duplicateService.RebuildSnapshotsAsync(reporter, jobCts.Token);

                    await CompleteJobAsync(
                        db,
                        jobId,
                        BackgroundJobStatuses.Completed,
                        result.GroupsFound,
                        result.GroupsFound,
                        result.GroupsFound,
                        0,
                        0,
                        JsonSerializer.Serialize(result, JsonOptions),
                        null,
                        null,
                        stoppingToken);
                    break;
                }

                case BackgroundJobTypes.PixaiTag:
                {
                    var taggingService = scope.ServiceProvider.GetRequiredService<IAutoTaggingService>();
                    var request = string.IsNullOrWhiteSpace(job.PayloadJson)
                        ? new RunAutoTaggingJobRequest()
                        : JsonSerializer.Deserialize<RunAutoTaggingJobRequest>(job.PayloadJson, JsonOptions)
                          ?? new RunAutoTaggingJobRequest();

                    var result = await taggingService.RunTaggingAsync(request, reporter, jobCts.Token);
                    var samples = result.Errors
                        .Select(e => new BackgroundJobErrorSample { ItemKey = e.FilePath, Reason = e.Reason })
                        .ToList();

                    await CompleteJobAsync(
                        db,
                        jobId,
                        result.FailedIllustrations > 0 ? BackgroundJobStatuses.CompletedWithErrors : BackgroundJobStatuses.Completed,
                        result.TotalCandidates,
                        result.ProcessedIllustrations,
                        result.TaggedIllustrations,
                        result.FailedIllustrations,
                        result.SkippedIllustrations,
                        JsonSerializer.Serialize(result, JsonOptions),
                        samples.Count > 0 ? JsonSerializer.Serialize(samples, JsonOptions) : null,
                        null,
                        stoppingToken);
                    break;
                }

                case BackgroundJobTypes.PixivSync:
                {
                    var pixivService = scope.ServiceProvider.GetRequiredService<IPixivSyncService>();
                    var request = string.IsNullOrWhiteSpace(job.PayloadJson)
                        ? new Application.Pixiv.RunPixivSyncJobRequest()
                        : JsonSerializer.Deserialize<Application.Pixiv.RunPixivSyncJobRequest>(job.PayloadJson, JsonOptions)
                          ?? new Application.Pixiv.RunPixivSyncJobRequest();

                    var result = await pixivService.RunSyncAsync(request, reporter, jobCts.Token);
                    var samples = result.Errors
                        .Select(e => new BackgroundJobErrorSample { ItemKey = e.ItemKey, Reason = e.Reason })
                        .ToList();

                    var hasErrors = result.FailedIllustrations > 0 || !string.IsNullOrWhiteSpace(result.StoppedEarlyReason);
                    await CompleteJobAsync(
                        db,
                        jobId,
                        hasErrors ? BackgroundJobStatuses.CompletedWithErrors : BackgroundJobStatuses.Completed,
                        result.TotalCandidateIllustrations,
                        result.ProcessedIllustrations,
                        result.SyncedIllustrations,
                        result.FailedIllustrations,
                        result.SkippedIllustrations,
                        JsonSerializer.Serialize(result, JsonOptions),
                        samples.Count > 0 ? JsonSerializer.Serialize(samples, JsonOptions) : null,
                        result.StoppedEarlyReason,
                        stoppingToken);
                    break;
                }

                default:
                    throw new NotSupportedException($"Job type '{job.JobType}' is not implemented yet.");
            }
        }
        catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
        {
            await MarkTerminalFailureAsync(db, jobId, BackgroundJobStatuses.Cancelled, "Cancelled by user.", stoppingToken);
        }
        catch (OperationCanceledException)
        {
            await MarkTerminalFailureAsync(db, jobId, BackgroundJobStatuses.Failed, "Interrupted by server shutdown.", CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error while processing background job {JobId} ({JobType})", jobId, job.JobType);
            await MarkTerminalFailureAsync(db, jobId, BackgroundJobStatuses.Failed, ex.Message, stoppingToken);
        }
        finally
        {
            _coordinator.UnregisterRunning(jobId);
            if (job.JobType is BackgroundJobTypes.Import or BackgroundJobTypes.PixaiTag or BackgroundJobTypes.PixivSync)
            {
                _initSignal.Notify();
            }
        }
    }

    private async Task EnqueuePostImportJobsAsync(
        IServiceProvider serviceProvider,
        ImportResult result,
        CancellationToken cancellationToken)
    {
        if (result.NewIllustrationIdsByRoot.Count == 0)
        {
            return;
        }

        var initService = serviceProvider.GetRequiredService<ILibraryInitializationService>();
        if (await initService.HasActiveOrPausedRunAsync(cancellationToken))
        {
            _logger.LogDebug("Skipped post-import auto-tagging/Pixiv sync enqueue while library initialization is active.");
            return;
        }

        var jobService = serviceProvider.GetRequiredService<IBackgroundJobService>();

        if (result.NewFiles + result.UpdatedFiles > 0)
        {
            try
            {
                await jobService.EnqueueAsync(BackgroundJobTypes.DuplicateScan, null, cancellationToken);
            }
            catch (InvalidOperationException)
            {
                // Duplicate scan already queued/running; ignore.
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Failed to enqueue post-import duplicate scan job.");
            }
        }

        var pathResolver = serviceProvider.GetRequiredService<IStoragePathResolver>();
        var rootsByName = pathResolver.GetConfiguredRoots()
            .ToDictionary(r => r.Name, r => r, StringComparer.OrdinalIgnoreCase);

        var autoTagIds = new List<Guid>();
        var autoPixivIds = new List<Guid>();

        foreach (var (rootName, ids) in result.NewIllustrationIdsByRoot)
        {
            if (ids.Count == 0 || !rootsByName.TryGetValue(rootName, out var root))
            {
                continue;
            }

            if (root.AutoTagOnImport)
            {
                autoTagIds.AddRange(ids);
            }

            if (root.AutoPixivSyncOnImport)
            {
                autoPixivIds.AddRange(ids);
            }
        }

        autoTagIds = autoTagIds.Distinct().ToList();
        autoPixivIds = autoPixivIds.Distinct().ToList();

        if (autoTagIds.Count > MaxIncrementalPostImportCount)
        {
            _logger.LogWarning(
                "Skipped post-import auto-tagging enqueue for {Count} illustrations (exceeds incremental cap of {Max}); use the Library Initialization pipeline for bulk drops.",
                autoTagIds.Count,
                MaxIncrementalPostImportCount);
        }
        else if (autoTagIds.Count > 0)
        {
            try
            {
                var taggingService = serviceProvider.GetRequiredService<IAutoTaggingService>();
                var status = await taggingService.GetStatusAsync(cancellationToken);
                if (status.Enabled && status.IsReady)
                {
                    var payload = JsonSerializer.Serialize(
                        new RunAutoTaggingJobRequest { IllustrationIds = autoTagIds, ForceRetag = false },
                        JsonOptions);
                    await jobService.EnqueueAsync(BackgroundJobTypes.PixaiTag, payload, cancellationToken);
                    result.AutoTagQueuedCount = autoTagIds.Count;
                }
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning("Skipped post-import auto-tagging enqueue: {Message}", ex.Message);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to enqueue post-import auto-tagging job.");
            }
        }

        if (autoPixivIds.Count > MaxIncrementalPostImportCount)
        {
            _logger.LogWarning(
                "Skipped post-import Pixiv sync enqueue for {Count} illustrations (exceeds incremental cap of {Max}); use the Library Initialization pipeline for bulk drops.",
                autoPixivIds.Count,
                MaxIncrementalPostImportCount);
        }
        else if (autoPixivIds.Count > 0)
        {
            try
            {
                var pixivService = serviceProvider.GetRequiredService<IPixivSyncService>();
                var status = await pixivService.GetStatusAsync(cancellationToken);
                if (status.Enabled && status.IsConfigured)
                {
                    var payload = JsonSerializer.Serialize(
                        new RunPixivSyncJobRequest { IllustrationIds = autoPixivIds, ForceResync = false },
                        JsonOptions);
                    await jobService.EnqueueAsync(BackgroundJobTypes.PixivSync, payload, cancellationToken);
                    result.AutoPixivSyncQueuedCount = autoPixivIds.Count;
                }
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning("Skipped post-import Pixiv sync enqueue: {Message}", ex.Message);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to enqueue post-import Pixiv sync job.");
            }
        }
    }

    private static async Task CompleteJobAsync(
        AppDbContext db,
        Guid jobId,
        string status,
        int totalItems,
        int processedItems,
        int succeededItems,
        int failedItems,
        int skippedItems,
        string? resultSummaryJson,
        string? errorSamplesJson,
        string? errorMessage,
        CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        await db.BackgroundJobs
            .Where(j => j.Id == jobId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(j => j.Status, status)
                .SetProperty(j => j.TotalItems, totalItems)
                .SetProperty(j => j.ProcessedItems, processedItems)
                .SetProperty(j => j.SucceededItems, succeededItems)
                .SetProperty(j => j.FailedItems, failedItems)
                .SetProperty(j => j.SkippedItems, skippedItems)
                .SetProperty(j => j.CurrentItemLabel, (string?)null)
                .SetProperty(j => j.ResultSummaryJson, resultSummaryJson)
                .SetProperty(j => j.ErrorSamplesJson, errorSamplesJson)
                .SetProperty(j => j.ErrorMessage, errorMessage)
                .SetProperty(j => j.CompletedAt, now)
                .SetProperty(j => j.UpdatedAt, now),
                cancellationToken);
    }

    private static async Task MarkTerminalFailureAsync(
        AppDbContext db,
        Guid jobId,
        string status,
        string errorMessage,
        CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        await db.BackgroundJobs
            .Where(j => j.Id == jobId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(j => j.Status, status)
                .SetProperty(j => j.CurrentItemLabel, (string?)null)
                .SetProperty(j => j.ErrorMessage, errorMessage)
                .SetProperty(j => j.CompletedAt, now)
                .SetProperty(j => j.UpdatedAt, now),
                cancellationToken);
    }
}
