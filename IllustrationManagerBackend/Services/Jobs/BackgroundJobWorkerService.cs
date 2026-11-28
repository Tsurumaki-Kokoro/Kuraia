using System.Text.Json;
using IllustrationManagerBackend.Application.Import;
using IllustrationManagerBackend.Application.Jobs;
using IllustrationManagerBackend.Application.Tagging;
using IllustrationManagerBackend.Infrastructure.Persistence;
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
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly BackgroundJobCoordinator _coordinator;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<BackgroundJobWorkerService> _logger;

    public BackgroundJobWorkerService(
        BackgroundJobCoordinator coordinator,
        IServiceScopeFactory scopeFactory,
        ILogger<BackgroundJobWorkerService> logger)
    {
        _coordinator = coordinator;
        _scopeFactory = scopeFactory;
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
                    var result = await importService.ImportAllAsync(reporter, jobCts.Token);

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
