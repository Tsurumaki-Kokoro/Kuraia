using System.Text.Json;
using Kuraia.Backend.Application.Import;
using Kuraia.Backend.Application.Initialization;
using Kuraia.Backend.Application.Jobs;
using Kuraia.Backend.Application.Pixiv;
using Kuraia.Backend.Application.Settings;
using Kuraia.Backend.Application.Tagging;
using Kuraia.Backend.Domain;
using Kuraia.Backend.Infrastructure.Persistence;
using Kuraia.Backend.Services.Jobs;
using Kuraia.Backend.Services.Paths;
using Kuraia.Backend.Services.Pixiv;
using Kuraia.Backend.Services.Settings;
using Kuraia.Backend.Services.Tagging;
using Microsoft.EntityFrameworkCore;
using PixivApi;

namespace Kuraia.Backend.Services.Initialization;

/// <summary>
/// Coordinates the multi-stage full-library initialization pipeline:
/// Importing -> Preparing (ONNX & Pixiv pre-check checklists) -> Running (parallel throttled tracks) -> Completed.
/// </summary>
public sealed class LibraryInitializationHostedService : BackgroundService
{
    private const string PixivPlatform = "pixiv";
    private const int PrecheckBatchSize = 1000;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly InitializationSignal _signal;
    private readonly ILogger<LibraryInitializationHostedService> _logger;

    public LibraryInitializationHostedService(
        IServiceScopeFactory scopeFactory,
        InitializationSignal signal,
        ILogger<LibraryInitializationHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _signal = signal;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Give BackgroundJobWorkerService a brief moment to mark stale running jobs after restart.
        await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessActiveRunTickAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unhandled error in LibraryInitializationHostedService tick.");
            }

            try
            {
                await _signal.WaitAsync(TimeSpan.FromSeconds(20), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task ProcessActiveRunTickAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var run = await db.LibraryInitializationRuns
            .AsNoTracking()
            .Where(r => InitializationRunStatuses.Active.Contains(r.Status))
            .OrderByDescending(r => r.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (run == null)
        {
            return;
        }

        if (run.Status == InitializationRunStatuses.Importing)
        {
            var advanced = await HandleImportingPhaseAsync(scope.ServiceProvider, db, run, cancellationToken);
            if (advanced)
            {
                _signal.Notify();
            }
            return;
        }

        if (run.Status == InitializationRunStatuses.Preparing)
        {
            var advanced = await HandlePreparingPhaseAsync(scope.ServiceProvider, db, run, cancellationToken);
            if (advanced)
            {
                _signal.Notify();
            }
            return;
        }

        if (run.Status == InitializationRunStatuses.Running)
        {
            await HandleRunningPhaseAsync(scope.ServiceProvider, db, run, cancellationToken);
        }
    }

    private static Task<bool> IsRunStillCurrentAsync(
        AppDbContext db,
        Guid runId,
        string expectedStatus,
        DateTimeOffset expectedUpdatedAt,
        CancellationToken cancellationToken)
    {
        return db.LibraryInitializationRuns
            .AsNoTracking()
            .AnyAsync(r =>
                r.Id == runId &&
                r.Status == expectedStatus &&
                r.UpdatedAt == expectedUpdatedAt,
                cancellationToken);
    }

    private static async Task TryCancelJobQuietlyAsync(
        IBackgroundJobService jobService,
        Guid jobId,
        CancellationToken cancellationToken)
    {
        try
        {
            await jobService.CancelJobAsync(jobId, cancellationToken);
        }
        catch
        {
            // Best-effort cancellation when a concurrent status change invalidated the tick.
        }
    }

    private async Task<bool> HandleImportingPhaseAsync(
        IServiceProvider serviceProvider,
        AppDbContext db,
        LibraryInitializationRun run,
        CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var expectedUpdatedAt = run.UpdatedAt;

        if (!run.ImportJobId.HasValue)
        {
            if (!await IsRunStillCurrentAsync(db, run.Id, InitializationRunStatuses.Importing, expectedUpdatedAt, cancellationToken))
            {
                return false;
            }

            var jobService = serviceProvider.GetRequiredService<IBackgroundJobService>();
            var targetRoots = LibraryInitializationService.DeserializeTargetRoots(run.TargetRootsJson);
            var payload = targetRoots is { Count: > 0 }
                ? JsonSerializer.Serialize(new RunImportJobRequest { TargetRoots = targetRoots }, JsonOptions)
                : null;
            try
            {
                var job = await jobService.EnqueueAsync(BackgroundJobTypes.Import, payload, cancellationToken);
                var updated = await db.LibraryInitializationRuns
                    .Where(r => r.Id == run.Id &&
                                r.Status == InitializationRunStatuses.Importing &&
                                r.UpdatedAt == expectedUpdatedAt &&
                                r.ImportJobId == null)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(r => r.ImportJobId, job.Id)
                        .SetProperty(r => r.UpdatedAt, now),
                        cancellationToken);

                if (updated == 0)
                {
                    await TryCancelJobQuietlyAsync(jobService, job.Id, cancellationToken);
                }
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogDebug("Initialization run {RunId} waiting to enqueue import job: {Message}", run.Id, ex.Message);
            }
            return false;
        }

        var importJob = await db.BackgroundJobs
            .AsNoTracking()
            .FirstOrDefaultAsync(j => j.Id == run.ImportJobId.Value, cancellationToken);

        if (importJob == null)
        {
            await db.LibraryInitializationRuns
                .Where(r => r.Id == run.Id &&
                            r.Status == InitializationRunStatuses.Importing &&
                            r.UpdatedAt == expectedUpdatedAt)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(r => r.ImportJobId, (Guid?)null)
                    .SetProperty(r => r.UpdatedAt, now),
                    cancellationToken);
            return false;
        }

        if (importJob.Status is BackgroundJobStatuses.Completed or BackgroundJobStatuses.CompletedWithErrors)
        {
            var updated = await db.LibraryInitializationRuns
                .Where(r => r.Id == run.Id &&
                            r.Status == InitializationRunStatuses.Importing &&
                            r.UpdatedAt == expectedUpdatedAt)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(r => r.ImportCompleted, true)
                    .SetProperty(r => r.Status, InitializationRunStatuses.Preparing)
                    .SetProperty(r => r.UpdatedAt, now),
                    cancellationToken);

            if (updated > 0)
            {
                _logger.LogInformation("Initialization run {RunId} finished import stage; advancing to pre-check.", run.Id);
                return true;
            }
            return false;
        }

        if (importJob.Status is BackgroundJobStatuses.Failed or BackgroundJobStatuses.Cancelled)
        {
            var pauseReason = importJob.ErrorMessage ?? $"Import job ended with status '{importJob.Status}'.";
            var updated = await db.LibraryInitializationRuns
                .Where(r => r.Id == run.Id &&
                            r.Status == InitializationRunStatuses.Importing &&
                            r.UpdatedAt == expectedUpdatedAt)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(r => r.Status, InitializationRunStatuses.Paused)
                    .SetProperty(r => r.PauseReason, pauseReason)
                    .SetProperty(r => r.ImportJobId, (Guid?)null)
                    .SetProperty(r => r.UpdatedAt, now),
                    cancellationToken);

            if (updated > 0)
            {
                _logger.LogWarning("Initialization run {RunId} paused because import job failed/cancelled: {Reason}", run.Id, pauseReason);
            }
        }

        return false;
    }

    private async Task<bool> HandlePreparingPhaseAsync(
        IServiceProvider serviceProvider,
        AppDbContext db,
        LibraryInitializationRun run,
        CancellationToken cancellationToken)
    {
        var expectedUpdatedAt = run.UpdatedAt;

        if (run.EnableAutoTag)
        {
            await BuildOnnxPrecheckAsync(serviceProvider, db, run, expectedUpdatedAt, cancellationToken);
            if (!await IsRunStillCurrentAsync(db, run.Id, InitializationRunStatuses.Preparing, expectedUpdatedAt, cancellationToken))
            {
                return false;
            }
        }

        if (run.EnablePixivSync)
        {
            await BuildPixivPrecheckAsync(serviceProvider, db, run, expectedUpdatedAt, cancellationToken);
            if (!await IsRunStillCurrentAsync(db, run.Id, InitializationRunStatuses.Preparing, expectedUpdatedAt, cancellationToken))
            {
                return false;
            }
        }

        var now = DateTimeOffset.UtcNow;
        var updated = await db.LibraryInitializationRuns
            .Where(r => r.Id == run.Id &&
                        r.Status == InitializationRunStatuses.Preparing &&
                        r.UpdatedAt == expectedUpdatedAt)
            .ExecuteUpdateAsync(s => s
                .SetProperty(r => r.AutoTagFilteredOutCount, run.AutoTagFilteredOutCount)
                .SetProperty(r => r.AutoTagTotal, run.AutoTagTotal)
                .SetProperty(r => r.PixivFilteredOutCount, run.PixivFilteredOutCount)
                .SetProperty(r => r.PixivTotal, run.PixivTotal)
                .SetProperty(r => r.PrecheckCompleted, true)
                .SetProperty(r => r.Status, InitializationRunStatuses.Running)
                .SetProperty(r => r.UpdatedAt, now),
                cancellationToken);

        if (updated == 0)
        {
            return false;
        }

        _logger.LogInformation(
            "Initialization run {RunId} pre-check complete. ONNX: {OnnxTotal} queued ({OnnxFiltered} filtered), Pixiv: {PixivTotal} queued ({PixivFiltered} filtered).",
            run.Id, run.AutoTagTotal, run.AutoTagFilteredOutCount, run.PixivTotal, run.PixivFilteredOutCount);
        return true;
    }

    private async Task BuildOnnxPrecheckAsync(
        IServiceProvider serviceProvider,
        AppDbContext db,
        LibraryInitializationRun run,
        DateTimeOffset expectedUpdatedAt,
        CancellationToken cancellationToken)
    {
        var taggingService = serviceProvider.GetRequiredService<IAutoTaggingService>();
        var pathResolver = serviceProvider.GetRequiredService<IStoragePathResolver>();
        var status = await taggingService.GetStatusAsync(cancellationToken);
        var providerName = status.ProviderName;
        var modelVersion = status.ModelVersion;
        var targetRoots = LibraryInitializationService.DeserializeTargetRoots(run.TargetRootsJson);

        var baseQuery = db.Illustrations
            .AsNoTracking()
            .Where(i => !i.IsDeleted);

        if (targetRoots is { Count: > 0 })
        {
            baseQuery = baseQuery.Where(i =>
                (i.Source != null && targetRoots.Contains(i.Source)) ||
                i.Files.Any(f => targetRoots.Contains(f.RootName)));
        }

        var candidates = await baseQuery
            .Where(i => !i.InferenceLogs.Any(l =>
                l.Provider == providerName &&
                l.ModelVersion == modelVersion &&
                l.Status == "succeeded"))
            .Where(i => !db.LibraryInitializationItems.Any(item =>
                item.RunId == run.Id &&
                item.Track == InitializationTracks.Onnx &&
                item.IllustrationId == i.Id))
            .OrderBy(i => i.CreatedAt)
            .Select(i => new
            {
                i.Id,
                i.Source,
                MainFile = i.Files
                    .Where(f => !f.IsMissing)
                    .OrderBy(f => f.LastModified)
                    .Select(f => new { f.RootName, f.FilePath, f.FileName })
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        var now = DateTimeOffset.UtcNow;
        var filteredOut = 0;
        var itemsToInsert = new List<LibraryInitializationItem>(PrecheckBatchSize);

        var previousAutoDetect = db.ChangeTracker.AutoDetectChangesEnabled;
        db.ChangeTracker.AutoDetectChangesEnabled = false;
        try
        {
            foreach (var c in candidates)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (c.MainFile == null)
                {
                    filteredOut++;
                    continue;
                }

                var rootName = !string.IsNullOrWhiteSpace(c.MainFile.RootName)
                    ? c.MainFile.RootName
                    : c.Source;
                var physicalPath = pathResolver.ResolvePhysicalFilePath(
                    c.MainFile.FilePath,
                    rootName,
                    fallbackToOtherRoots: true);

                if (string.IsNullOrWhiteSpace(physicalPath) || !File.Exists(physicalPath))
                {
                    filteredOut++;
                    continue;
                }

                itemsToInsert.Add(new LibraryInitializationItem
                {
                    Id = Guid.NewGuid(),
                    RunId = run.Id,
                    IllustrationId = c.Id,
                    Track = InitializationTracks.Onnx,
                    Status = InitializationItemStatuses.Pending,
                    FileLabel = c.MainFile.FileName,
                    CreatedAt = now
                });

                if (itemsToInsert.Count >= PrecheckBatchSize)
                {
                    await db.LibraryInitializationItems.AddRangeAsync(itemsToInsert, cancellationToken);
                    await db.SaveChangesAsync(cancellationToken);
                    db.ChangeTracker.Clear();
                    itemsToInsert.Clear();
                    if (!await IsRunStillCurrentAsync(db, run.Id, InitializationRunStatuses.Preparing, expectedUpdatedAt, cancellationToken))
                    {
                        return;
                    }
                }
            }

            if (itemsToInsert.Count > 0)
            {
                await db.LibraryInitializationItems.AddRangeAsync(itemsToInsert, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
                db.ChangeTracker.Clear();
            }
        }
        finally
        {
            db.ChangeTracker.AutoDetectChangesEnabled = previousAutoDetect;
        }

        run.AutoTagFilteredOutCount = filteredOut;
        run.AutoTagTotal = await db.LibraryInitializationItems
            .AsNoTracking()
            .CountAsync(i => i.RunId == run.Id && i.Track == InitializationTracks.Onnx, cancellationToken);
    }

    private async Task BuildPixivPrecheckAsync(
        IServiceProvider serviceProvider,
        AppDbContext db,
        LibraryInitializationRun run,
        DateTimeOffset expectedUpdatedAt,
        CancellationToken cancellationToken)
    {
        var runtimeSettings = serviceProvider.GetRequiredService<IRuntimeSettingsService>();
        var customPatterns = runtimeSettings.GetEffectivePixiv().CustomFilenamePatterns;
        var targetRoots = LibraryInitializationService.DeserializeTargetRoots(run.TargetRootsJson);

        var baseQuery = db.Illustrations
            .AsNoTracking()
            .Where(i => !i.IsDeleted);

        if (targetRoots is { Count: > 0 })
        {
            baseQuery = baseQuery.Where(i =>
                (i.Source != null && targetRoots.Contains(i.Source)) ||
                i.Files.Any(f => targetRoots.Contains(f.RootName)));
        }

        var candidates = await baseQuery
            .Where(i => !i.ExternalSources.Any(s =>
                s.Platform == PixivPlatform &&
                (s.SyncStatus == "synced" || s.SyncStatus == "deleted_on_source")))
            .Where(i => !db.LibraryInitializationItems.Any(item =>
                item.RunId == run.Id &&
                item.Track == InitializationTracks.Pixiv &&
                item.IllustrationId == i.Id))
            .OrderBy(i => i.CreatedAt)
            .Select(i => new
            {
                i.Id,
                MainFile = i.Files
                    .OrderBy(f => f.LastModified)
                    .Select(f => new { f.FilePath, f.FileName })
                    .FirstOrDefault(),
                PixivSource = i.ExternalSources
                    .Where(s => s.Platform == PixivPlatform)
                    .Select(s => new { s.ExternalId, s.PageIndex, s.SyncStatus })
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        var now = DateTimeOffset.UtcNow;
        var filteredOut = 0;
        var itemsToInsert = new List<LibraryInitializationItem>(PrecheckBatchSize);

        var previousAutoDetect = db.ChangeTracker.AutoDetectChangesEnabled;
        db.ChangeTracker.AutoDetectChangesEnabled = false;
        try
        {
            foreach (var c in candidates)
            {
                cancellationToken.ThrowIfCancellationRequested();

                string? pid = null;
                int? pageIndex = null;

                if (c.PixivSource != null &&
                    !string.IsNullOrWhiteSpace(c.PixivSource.ExternalId) &&
                    !string.Equals(c.PixivSource.SyncStatus, "not_matched", StringComparison.OrdinalIgnoreCase))
                {
                    pid = c.PixivSource.ExternalId.Trim();
                    pageIndex = c.PixivSource.PageIndex;
                }
                else
                {
                    var parsed = PixivFilenameParser.ParseFromPath(c.MainFile?.FilePath, customPatterns);
                    if (parsed != null)
                    {
                        pid = parsed.Pid;
                        pageIndex = parsed.PageIndex;
                    }
                }

                if (string.IsNullOrWhiteSpace(pid))
                {
                    filteredOut++;
                    continue;
                }

                itemsToInsert.Add(new LibraryInitializationItem
                {
                    Id = Guid.NewGuid(),
                    RunId = run.Id,
                    IllustrationId = c.Id,
                    Track = InitializationTracks.Pixiv,
                    Status = InitializationItemStatuses.Pending,
                    ExternalId = pid,
                    PageIndex = pageIndex,
                    FileLabel = c.MainFile?.FileName,
                    CreatedAt = now
                });

                if (itemsToInsert.Count >= PrecheckBatchSize)
                {
                    await db.LibraryInitializationItems.AddRangeAsync(itemsToInsert, cancellationToken);
                    await db.SaveChangesAsync(cancellationToken);
                    db.ChangeTracker.Clear();
                    itemsToInsert.Clear();
                    if (!await IsRunStillCurrentAsync(db, run.Id, InitializationRunStatuses.Preparing, expectedUpdatedAt, cancellationToken))
                    {
                        return;
                    }
                }
            }

            if (itemsToInsert.Count > 0)
            {
                await db.LibraryInitializationItems.AddRangeAsync(itemsToInsert, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
                db.ChangeTracker.Clear();
            }
        }
        finally
        {
            db.ChangeTracker.AutoDetectChangesEnabled = previousAutoDetect;
        }

        run.PixivFilteredOutCount = filteredOut;
        run.PixivTotal = await db.LibraryInitializationItems
            .AsNoTracking()
            .CountAsync(i => i.RunId == run.Id && i.Track == InitializationTracks.Pixiv, cancellationToken);
    }

    private async Task HandleRunningPhaseAsync(
        IServiceProvider serviceProvider,
        AppDbContext db,
        LibraryInitializationRun run,
        CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var expectedUpdatedAt = run.UpdatedAt;
        var origQuotaDate = run.PixivQuotaDate;
        var origQuotaUsed = run.PixivQuotaUsedToday;
        var origAutoTagJobId = run.ActiveAutoTagJobId;
        var origAutoTagLastRunAt = run.AutoTagLastRunAt;
        var origAutoTagPausedReason = run.AutoTagPausedReason;
        var origPixivJobId = run.ActivePixivJobId;
        var origPixivLastRunAt = run.PixivLastRunAt;
        var origPixivCooldownUntil = run.PixivCooldownUntil;
        var origPixivPausedReason = run.PixivPausedReason;

        var tz = LibraryInitializationService.ResolveTimeZone(run.TimeZoneId, out _);
        var localNow = TimeZoneInfo.ConvertTime(now, tz);
        var localDate = localNow.ToString("yyyy-MM-dd");

        if (!string.Equals(run.PixivQuotaDate, localDate, StringComparison.Ordinal))
        {
            run.PixivQuotaDate = localDate;
            run.PixivQuotaUsedToday = 0;
        }

        await ReconcileActiveOnnxJobAsync(db, run, cancellationToken);
        await ReconcileActivePixivJobAsync(db, run, now, cancellationToken);

        if (!await IsRunStillCurrentAsync(db, run.Id, InitializationRunStatuses.Running, expectedUpdatedAt, cancellationToken))
        {
            return;
        }

        var jobService = serviceProvider.GetRequiredService<IBackgroundJobService>();

        var newlyEnqueuedOnnxJobId = await TryScheduleOnnxBatchAsync(db, jobService, run, expectedUpdatedAt, now, localNow.Hour, cancellationToken);
        var newlyEnqueuedPixivJobId = await TrySchedulePixivBatchAsync(db, jobService, run, expectedUpdatedAt, now, cancellationToken);

        var onnxPending = run.EnableAutoTag
            ? await db.LibraryInitializationItems.AsNoTracking()
                .CountAsync(i => i.RunId == run.Id && i.Track == InitializationTracks.Onnx && i.Status == InitializationItemStatuses.Pending, cancellationToken)
            : 0;

        var pixivPending = run.EnablePixivSync
            ? await db.LibraryInitializationItems.AsNoTracking()
                .CountAsync(i => i.RunId == run.Id && i.Track == InitializationTracks.Pixiv && i.Status == InitializationItemStatuses.Pending, cancellationToken)
            : 0;

        var onnxDone = !run.EnableAutoTag || (onnxPending == 0 && !run.ActiveAutoTagJobId.HasValue);
        var pixivDone = !run.EnablePixivSync || (pixivPending == 0 && !run.ActivePixivJobId.HasValue);

        if (onnxDone && pixivDone)
        {
            var updatedCompleted = await db.LibraryInitializationRuns
                .Where(r => r.Id == run.Id &&
                            r.Status == InitializationRunStatuses.Running &&
                            r.UpdatedAt == expectedUpdatedAt)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(r => r.Status, InitializationRunStatuses.Completed)
                    .SetProperty(r => r.CompletedAt, now)
                    .SetProperty(r => r.PixivQuotaDate, run.PixivQuotaDate)
                    .SetProperty(r => r.PixivQuotaUsedToday, run.PixivQuotaUsedToday)
                    .SetProperty(r => r.ActiveAutoTagJobId, run.ActiveAutoTagJobId)
                    .SetProperty(r => r.AutoTagLastRunAt, run.AutoTagLastRunAt)
                    .SetProperty(r => r.AutoTagPausedReason, run.AutoTagPausedReason)
                    .SetProperty(r => r.ActivePixivJobId, run.ActivePixivJobId)
                    .SetProperty(r => r.PixivLastRunAt, run.PixivLastRunAt)
                    .SetProperty(r => r.PixivCooldownUntil, run.PixivCooldownUntil)
                    .SetProperty(r => r.PixivPausedReason, run.PixivPausedReason)
                    .SetProperty(r => r.UpdatedAt, now),
                    cancellationToken);

            if (updatedCompleted == 0)
            {
                if (newlyEnqueuedOnnxJobId.HasValue)
                {
                    await TryCancelJobQuietlyAsync(jobService, newlyEnqueuedOnnxJobId.Value, cancellationToken);
                }
                if (newlyEnqueuedPixivJobId.HasValue)
                {
                    await TryCancelJobQuietlyAsync(jobService, newlyEnqueuedPixivJobId.Value, cancellationToken);
                }
                return;
            }

            _logger.LogInformation("Initialization run {RunId} completed.", run.Id);

            if (run.EnableDailyAutomationOnComplete)
            {
                await EnableDailyAutomationAsync(serviceProvider, run, cancellationToken);
            }

            try
            {
                await jobService.EnqueueAsync(BackgroundJobTypes.DuplicateScan, null, cancellationToken);
                _logger.LogInformation("Enqueued background duplicate snapshot scan after initialization run {RunId}.", run.Id);
            }
            catch (InvalidOperationException)
            {
                // Duplicate scan already queued or running.
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to enqueue post-initialization duplicate scan.");
            }
            return;
        }

        var hasChanges =
            !string.Equals(run.PixivQuotaDate, origQuotaDate, StringComparison.Ordinal) ||
            run.PixivQuotaUsedToday != origQuotaUsed ||
            run.ActiveAutoTagJobId != origAutoTagJobId ||
            run.AutoTagLastRunAt != origAutoTagLastRunAt ||
            !string.Equals(run.AutoTagPausedReason, origAutoTagPausedReason, StringComparison.Ordinal) ||
            run.ActivePixivJobId != origPixivJobId ||
            run.PixivLastRunAt != origPixivLastRunAt ||
            run.PixivCooldownUntil != origPixivCooldownUntil ||
            !string.Equals(run.PixivPausedReason, origPixivPausedReason, StringComparison.Ordinal);

        if (!hasChanges)
        {
            return;
        }

        var updatedRunning = await db.LibraryInitializationRuns
            .Where(r => r.Id == run.Id &&
                        r.Status == InitializationRunStatuses.Running &&
                        r.UpdatedAt == expectedUpdatedAt)
            .ExecuteUpdateAsync(s => s
                .SetProperty(r => r.PixivQuotaDate, run.PixivQuotaDate)
                .SetProperty(r => r.PixivQuotaUsedToday, run.PixivQuotaUsedToday)
                .SetProperty(r => r.ActiveAutoTagJobId, run.ActiveAutoTagJobId)
                .SetProperty(r => r.AutoTagLastRunAt, run.AutoTagLastRunAt)
                .SetProperty(r => r.AutoTagPausedReason, run.AutoTagPausedReason)
                .SetProperty(r => r.ActivePixivJobId, run.ActivePixivJobId)
                .SetProperty(r => r.PixivLastRunAt, run.PixivLastRunAt)
                .SetProperty(r => r.PixivCooldownUntil, run.PixivCooldownUntil)
                .SetProperty(r => r.PixivPausedReason, run.PixivPausedReason)
                .SetProperty(r => r.UpdatedAt, now),
                cancellationToken);

        if (updatedRunning == 0)
        {
            if (newlyEnqueuedOnnxJobId.HasValue)
            {
                await TryCancelJobQuietlyAsync(jobService, newlyEnqueuedOnnxJobId.Value, cancellationToken);
            }
            if (newlyEnqueuedPixivJobId.HasValue)
            {
                await TryCancelJobQuietlyAsync(jobService, newlyEnqueuedPixivJobId.Value, cancellationToken);
            }
        }
    }

    private async Task ReconcileActiveOnnxJobAsync(
        AppDbContext db,
        LibraryInitializationRun run,
        CancellationToken cancellationToken)
    {
        if (!run.ActiveAutoTagJobId.HasValue)
        {
            return;
        }

        var job = await db.BackgroundJobs
            .AsNoTracking()
            .FirstOrDefaultAsync(j => j.Id == run.ActiveAutoTagJobId.Value, cancellationToken);

        if (job == null)
        {
            run.ActiveAutoTagJobId = null;
            return;
        }

        if (job.Status is BackgroundJobStatuses.Queued or BackgroundJobStatuses.Running)
        {
            return;
        }

        if (job.Status == BackgroundJobStatuses.Cancelled)
        {
            run.AutoTagPausedReason = "Paused because the active ONNX tagging job was cancelled by user.";
        }
        else if (job.Status == BackgroundJobStatuses.Failed && job.ProcessedItems == 0 && !string.IsNullOrWhiteSpace(job.ErrorMessage))
        {
            run.AutoTagPausedReason = job.ErrorMessage;
        }

        run.ActiveAutoTagJobId = null;
    }

    private async Task ReconcileActivePixivJobAsync(
        AppDbContext db,
        LibraryInitializationRun run,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (!run.ActivePixivJobId.HasValue)
        {
            return;
        }

        var job = await db.BackgroundJobs
            .AsNoTracking()
            .FirstOrDefaultAsync(j => j.Id == run.ActivePixivJobId.Value, cancellationToken);

        if (job == null)
        {
            run.ActivePixivJobId = null;
            return;
        }

        if (job.Status is BackgroundJobStatuses.Queued or BackgroundJobStatuses.Running)
        {
            return;
        }

        PixivSyncJobResultDto? summary = null;
        if (!string.IsNullOrWhiteSpace(job.ResultSummaryJson))
        {
            try
            {
                summary = JsonSerializer.Deserialize<PixivSyncJobResultDto>(job.ResultSummaryJson, JsonOptions);
            }
            catch
            {
                // Ignore malformed summary JSON.
            }
        }

        if (summary != null && summary.UniquePidsRequested > 0)
        {
            run.PixivQuotaUsedToday += summary.UniquePidsRequested;
        }

        if (job.Status == BackgroundJobStatuses.Cancelled)
        {
            run.PixivPausedReason = "Paused because the active Pixiv sync job was cancelled by user.";
        }
        else
        {
            var earlyReason = summary?.StoppedEarlyReason ?? (job.Status == BackgroundJobStatuses.Failed ? job.ErrorMessage : null);
            if (!string.IsNullOrWhiteSpace(earlyReason))
            {
                if (IsAuthFailureReason(earlyReason))
                {
                    run.PixivPausedReason = earlyReason;
                }
                else
                {
                    run.PixivCooldownUntil = now.AddHours(Math.Clamp(run.PixivCooldownHours, 1, 48));
                }
            }
        }

        run.ActivePixivJobId = null;
    }

    private async Task<Guid?> TryScheduleOnnxBatchAsync(
        AppDbContext db,
        IBackgroundJobService jobService,
        LibraryInitializationRun run,
        DateTimeOffset expectedUpdatedAt,
        DateTimeOffset now,
        int localHour,
        CancellationToken cancellationToken)
    {
        if (!run.EnableAutoTag ||
            run.ActiveAutoTagJobId.HasValue ||
            !string.IsNullOrWhiteSpace(run.AutoTagPausedReason))
        {
            return null;
        }

        if (!LibraryInitializationService.IsHourWithinWindow(localHour, run.AutoTagWindowStartHour, run.AutoTagWindowEndHour))
        {
            return null;
        }

        if (run.AutoTagLastRunAt.HasValue &&
            now - run.AutoTagLastRunAt.Value < TimeSpan.FromMinutes(Math.Clamp(run.AutoTagIntervalMinutes, 1, 1440)))
        {
            return null;
        }

        var batchIds = await db.LibraryInitializationItems
            .AsNoTracking()
            .Where(i => i.RunId == run.Id && i.Track == InitializationTracks.Onnx && i.Status == InitializationItemStatuses.Pending)
            .OrderBy(i => i.CreatedAt)
            .ThenBy(i => i.Id)
            .Take(Math.Clamp(run.AutoTagBatchSize, 1, 500))
            .Select(i => i.IllustrationId)
            .ToListAsync(cancellationToken);

        if (batchIds.Count == 0)
        {
            return null;
        }

        if (!await IsRunStillCurrentAsync(db, run.Id, InitializationRunStatuses.Running, expectedUpdatedAt, cancellationToken))
        {
            return null;
        }

        var payload = JsonSerializer.Serialize(new RunAutoTaggingJobRequest
        {
            IllustrationIds = batchIds,
            ForceRetag = false,
            RetryFailed = true,
            InitializationRunId = run.Id
        }, JsonOptions);

        try
        {
            var job = await jobService.EnqueueAsync(BackgroundJobTypes.PixaiTag, payload, cancellationToken);
            run.ActiveAutoTagJobId = job.Id;
            run.AutoTagLastRunAt = now;
            return job.Id;
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogDebug("Initialization ONNX track deferred because slot is busy: {Message}", ex.Message);
            return null;
        }
    }

    private async Task<Guid?> TrySchedulePixivBatchAsync(
        AppDbContext db,
        IBackgroundJobService jobService,
        LibraryInitializationRun run,
        DateTimeOffset expectedUpdatedAt,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (!run.EnablePixivSync ||
            run.ActivePixivJobId.HasValue ||
            !string.IsNullOrWhiteSpace(run.PixivPausedReason))
        {
            return null;
        }

        if (run.PixivCooldownUntil.HasValue && now < run.PixivCooldownUntil.Value)
        {
            return null;
        }

        var remainingQuota = run.PixivDailyQuota - run.PixivQuotaUsedToday;
        if (remainingQuota <= 0)
        {
            return null;
        }

        if (run.PixivLastRunAt.HasValue &&
            now - run.PixivLastRunAt.Value < TimeSpan.FromMinutes(Math.Clamp(run.PixivIntervalMinutes, 1, 1440)))
        {
            return null;
        }

        var pidLimit = Math.Min(Math.Clamp(run.PixivBatchSize, 1, 200), remainingQuota);

        var nextPids = await db.LibraryInitializationItems
            .AsNoTracking()
            .Where(i =>
                i.RunId == run.Id &&
                i.Track == InitializationTracks.Pixiv &&
                i.Status == InitializationItemStatuses.Pending &&
                i.ExternalId != null)
            .GroupBy(i => i.ExternalId!)
            .OrderBy(g => g.Min(x => x.CreatedAt))
            .Take(pidLimit)
            .Select(g => g.Key)
            .ToListAsync(cancellationToken);

        if (nextPids.Count == 0)
        {
            return null;
        }

        // Pull all pending pages sharing the selected PIDs so multi-page works sync in 1 API request.
        var batchIds = await db.LibraryInitializationItems
            .AsNoTracking()
            .Where(i =>
                i.RunId == run.Id &&
                i.Track == InitializationTracks.Pixiv &&
                i.Status == InitializationItemStatuses.Pending &&
                i.ExternalId != null &&
                nextPids.Contains(i.ExternalId))
            .Select(i => i.IllustrationId)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (batchIds.Count == 0)
        {
            return null;
        }

        if (!await IsRunStillCurrentAsync(db, run.Id, InitializationRunStatuses.Running, expectedUpdatedAt, cancellationToken))
        {
            return null;
        }

        var payload = JsonSerializer.Serialize(new RunPixivSyncJobRequest
        {
            IllustrationIds = batchIds,
            ForceResync = false,
            RetryFailed = true,
            DownloadAuthorAvatars = run.PixivDownloadAuthorAvatars,
            InitializationRunId = run.Id
        }, JsonOptions);

        try
        {
            var job = await jobService.EnqueueAsync(BackgroundJobTypes.PixivSync, payload, cancellationToken);
            run.ActivePixivJobId = job.Id;
            run.PixivLastRunAt = now;
            return job.Id;
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogDebug("Initialization Pixiv track deferred because slot is busy: {Message}", ex.Message);
            return null;
        }
    }

    private async Task EnableDailyAutomationAsync(
        IServiceProvider serviceProvider,
        LibraryInitializationRun run,
        CancellationToken cancellationToken)
    {
        try
        {
            var runtimeSettings = serviceProvider.GetRequiredService<IRuntimeSettingsService>();
            var pathResolver = serviceProvider.GetRequiredService<IStoragePathResolver>();
            var current = await runtimeSettings.GetSettingsDtoAsync(cancellationToken);
            var targetRoots = LibraryInitializationService.DeserializeTargetRoots(run.TargetRootsJson);
            var targetSet = targetRoots is { Count: > 0 }
                ? targetRoots.ToHashSet(StringComparer.OrdinalIgnoreCase)
                : null;

            await runtimeSettings.UpdateAsync(new UpdateRuntimeSettingsRequest
            {
                Automation = new AutomationSettingsDto
                {
                    AutoImportEnabled = true,
                    ImportIntervalMinutes = current.Automation.ImportIntervalMinutes,
                    InitialDelaySeconds = current.Automation.InitialDelaySeconds
                },
                StorageRoots = current.StorageRoots.Select(r =>
                {
                    var isTarget = targetSet == null || targetSet.Contains(r.Name);
                    return new UpdateStorageRootPolicyItem
                    {
                        Name = r.Name,
                        AutoTagOnImport = isTarget ? run.EnableAutoTag : r.AutoTagOnImport,
                        AutoPixivSyncOnImport = isTarget ? run.EnablePixivSync : r.AutoPixivSyncOnImport
                    };
                }).ToList()
            }, cancellationToken);

            await pathResolver.ReloadManagedRootsAsync(cancellationToken);

            _logger.LogInformation("Enabled daily incremental automation after completing initialization run {RunId}.", run.Id);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to auto-enable daily incremental automation after initialization run {RunId}.", run.Id);
        }
    }

    private static bool IsAuthFailureReason(string reason)
    {
        return reason.Contains("auth", StringComparison.OrdinalIgnoreCase) ||
               reason.Contains("token", StringComparison.OrdinalIgnoreCase) ||
               reason.Contains("401", StringComparison.OrdinalIgnoreCase) ||
               reason.Contains("oauth", StringComparison.OrdinalIgnoreCase);
    }
}
