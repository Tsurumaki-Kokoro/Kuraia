using System.Text.Json;
using Kuraia.Backend.Application.Illustrations;
using Kuraia.Backend.Application.Initialization;
using Kuraia.Backend.Application.Jobs;
using Kuraia.Backend.Domain;
using Kuraia.Backend.Infrastructure.Persistence;
using Kuraia.Backend.Services.Jobs;
using Kuraia.Backend.Services.Paths;
using Kuraia.Backend.Services.Pixiv;
using Kuraia.Backend.Services.Tagging;
using Microsoft.EntityFrameworkCore;

namespace Kuraia.Backend.Services.Initialization;

public sealed class LibraryInitializationService : ILibraryInitializationService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly AppDbContext _dbContext;
    private readonly IBackgroundJobService _jobService;
    private readonly IAutoTaggingService _autoTaggingService;
    private readonly IPixivSyncService _pixivSyncService;
    private readonly IStoragePathResolver _storagePathResolver;
    private readonly InitializationSignal _signal;

    public LibraryInitializationService(
        AppDbContext dbContext,
        IBackgroundJobService jobService,
        IAutoTaggingService autoTaggingService,
        IPixivSyncService pixivSyncService,
        IStoragePathResolver storagePathResolver,
        InitializationSignal signal)
    {
        _dbContext = dbContext;
        _jobService = jobService;
        _autoTaggingService = autoTaggingService;
        _pixivSyncService = pixivSyncService;
        _storagePathResolver = storagePathResolver;
        _signal = signal;
    }

    public async Task<InitializationOverviewDto> GetOverviewAsync(CancellationToken cancellationToken = default)
    {
        var activeRunEntity = await _dbContext.LibraryInitializationRuns
            .AsNoTracking()
            .Where(r => InitializationRunStatuses.ActiveOrPaused.Contains(r.Status))
            .OrderByDescending(r => r.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        var latestRunEntity = activeRunEntity ?? await _dbContext.LibraryInitializationRuns
            .AsNoTracking()
            .OrderByDescending(r => r.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        var activeDto = activeRunEntity == null ? null : await BuildRunDtoAsync(activeRunEntity, cancellationToken);
        var latestDto = activeRunEntity != null && latestRunEntity != null && activeRunEntity.Id == latestRunEntity.Id
            ? activeDto
            : latestRunEntity == null
                ? null
                : await BuildRunDtoAsync(latestRunEntity, cancellationToken);

        var hasActive = activeDto != null;
        var blocksManualImport = activeDto?.Status is InitializationRunStatuses.Importing or InitializationRunStatuses.Preparing;
        var blocksMissingScan = activeDto?.Status == InitializationRunStatuses.Importing;
        var gateMessage = blocksManualImport
            ? $"Library initialization is currently '{activeDto!.Status}'. Manual import is temporarily paused until pre-check completes."
            : hasActive
                ? $"Library initialization is currently '{activeDto!.Status}'. Manual library import is available; cancel the current run to start a new initialization pipeline."
                : null;

        return new InitializationOverviewDto
        {
            ActiveRun = activeDto,
            LatestRun = latestDto,
            HasActiveRun = hasActive,
            BlocksManualImport = blocksManualImport,
            BlocksMissingScan = blocksMissingScan,
            GateMessage = gateMessage
        };
    }

    public async Task<InitializationRunDto?> GetRunByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var run = await _dbContext.LibraryInitializationRuns
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        return run == null ? null : await BuildRunDtoAsync(run, cancellationToken);
    }

    public async Task<PagedResult<InitializationItemDto>> GetItemsAsync(
        Guid runId,
        InitializationItemQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var baseQuery = _dbContext.LibraryInitializationItems
            .AsNoTracking()
            .Where(i => i.RunId == runId);

        if (!string.IsNullOrWhiteSpace(query.Track))
        {
            var track = query.Track.Trim().ToLowerInvariant();
            baseQuery = baseQuery.Where(i => i.Track == track);
        }

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            var status = query.Status.Trim().ToLowerInvariant();
            baseQuery = baseQuery.Where(i => i.Status == status);
        }

        var totalItems = await baseQuery.LongCountAsync(cancellationToken);
        var totalPages = totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize);

        var items = await baseQuery
            .OrderByDescending(i => i.ProcessedAt ?? i.CreatedAt)
            .ThenBy(i => i.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(i => new InitializationItemDto
            {
                Id = i.Id,
                IllustrationId = i.IllustrationId,
                Track = i.Track,
                Status = i.Status,
                ExternalId = i.ExternalId,
                PageIndex = i.PageIndex,
                FileLabel = i.FileLabel,
                ErrorMessage = i.ErrorMessage,
                AttemptCount = i.AttemptCount,
                CreatedAt = i.CreatedAt,
                ProcessedAt = i.ProcessedAt
            })
            .ToListAsync(cancellationToken);

        return new PagedResult<InitializationItemDto>
        {
            Page = page,
            PageSize = pageSize,
            TotalItems = totalItems,
            TotalPages = totalPages,
            Items = items
        };
    }

    public async Task<InitializationRunDto> StartRunAsync(
        StartInitializationRunRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!request.RunImport && !request.EnableAutoTag && !request.EnablePixivSync)
        {
            throw new ArgumentException("At least one initialization stage (import, ONNX auto-tagging, or Pixiv sync) must be enabled.");
        }

        if ((request.AutoTagWindowStartHour.HasValue && !request.AutoTagWindowEndHour.HasValue) ||
            (!request.AutoTagWindowStartHour.HasValue && request.AutoTagWindowEndHour.HasValue))
        {
            throw new ArgumentException("Both AutoTagWindowStartHour and AutoTagWindowEndHour must be provided together.");
        }

        if (request.AutoTagWindowStartHour is < 0 or > 23 || request.AutoTagWindowEndHour is < 0 or > 23)
        {
            throw new ArgumentException("Time window hours must be between 0 and 23.");
        }

        var hasActive = await HasActiveOrPausedRunAsync(cancellationToken);
        if (hasActive)
        {
            throw new InvalidOperationException("An active or paused initialization run already exists. Pause/cancel or resume the existing run first.");
        }

        if (request.EnableAutoTag)
        {
            var tagStatus = await _autoTaggingService.GetStatusAsync(cancellationToken);
            if (!tagStatus.Enabled || !tagStatus.IsReady)
            {
                throw new InvalidOperationException(tagStatus.Reason ?? "Auto-tagging provider is not enabled or ready.");
            }
        }

        if (request.EnablePixivSync)
        {
            var pixivStatus = await _pixivSyncService.GetStatusAsync(cancellationToken);
            if (!pixivStatus.Enabled || !pixivStatus.IsConfigured)
            {
                throw new InvalidOperationException("Pixiv sync is not enabled or missing a valid refresh token.");
            }
        }

        List<string>? normalizedTargetRoots = null;
        if (request.TargetRoots is { Count: > 0 })
        {
            var configuredRoots = _storagePathResolver.GetConfiguredRoots();
            normalizedTargetRoots = new List<string>();
            foreach (var rawName in request.TargetRoots.Where(r => !string.IsNullOrWhiteSpace(r)))
            {
                var matched = configuredRoots.FirstOrDefault(r =>
                    string.Equals(r.Name, rawName.Trim(), StringComparison.OrdinalIgnoreCase));
                if (matched == null)
                {
                    throw new ArgumentException($"Target library '{rawName.Trim()}' does not exist.");
                }
                if (!normalizedTargetRoots.Contains(matched.Name, StringComparer.OrdinalIgnoreCase))
                {
                    normalizedTargetRoots.Add(matched.Name);
                }
            }

            if (normalizedTargetRoots.Count == 0)
            {
                normalizedTargetRoots = null;
            }
        }

        var now = DateTimeOffset.UtcNow;
        var tz = ResolveTimeZone(request.TimeZoneId, out var resolvedTimeZoneId);
        var localDate = TimeZoneInfo.ConvertTime(now, tz).ToString("yyyy-MM-dd");

        var run = new LibraryInitializationRun
        {
            Id = Guid.NewGuid(),
            Status = request.RunImport ? InitializationRunStatuses.Importing : InitializationRunStatuses.Preparing,
            TimeZoneId = resolvedTimeZoneId,
            TargetRootsJson = normalizedTargetRoots == null ? null : JsonSerializer.Serialize(normalizedTargetRoots, JsonOptions),
            RunImport = request.RunImport,
            ImportCompleted = !request.RunImport,
            PrecheckCompleted = false,
            EnableAutoTag = request.EnableAutoTag,
            AutoTagBatchSize = Math.Clamp(request.AutoTagBatchSize, 1, 500),
            AutoTagIntervalMinutes = Math.Clamp(request.AutoTagIntervalMinutes, 1, 1440),
            AutoTagWindowStartHour = request.AutoTagWindowStartHour,
            AutoTagWindowEndHour = request.AutoTagWindowEndHour,
            EnablePixivSync = request.EnablePixivSync,
            PixivBatchSize = Math.Clamp(request.PixivBatchSize, 1, 200),
            PixivIntervalMinutes = Math.Clamp(request.PixivIntervalMinutes, 1, 1440),
            PixivDailyQuota = Math.Clamp(request.PixivDailyQuota, 10, 5000),
            PixivCooldownHours = Math.Clamp(request.PixivCooldownHours, 1, 48),
            PixivDownloadAuthorAvatars = request.PixivDownloadAuthorAvatars,
            PixivQuotaDate = localDate,
            EnableDailyAutomationOnComplete = request.EnableDailyAutomationOnComplete,
            CreatedAt = now,
            StartedAt = now,
            UpdatedAt = now
        };

        _dbContext.LibraryInitializationRuns.Add(run);
        await _dbContext.SaveChangesAsync(cancellationToken);
        _signal.Notify();

        return await BuildRunDtoAsync(run, cancellationToken);
    }

    public async Task<InitializationRunDto?> PauseRunAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var run = await _dbContext.LibraryInitializationRuns.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (run == null)
        {
            return null;
        }

        if (run.Status is InitializationRunStatuses.Completed or InitializationRunStatuses.Cancelled)
        {
            throw new InvalidOperationException($"Cannot pause initialization run in '{run.Status}' state.");
        }

        var importJobIdToCancel = !run.ImportCompleted ? run.ImportJobId : null;
        var autoTagJobIdToCancel = run.ActiveAutoTagJobId;
        var pixivJobIdToCancel = run.ActivePixivJobId;

        if (run.Status != InitializationRunStatuses.Paused)
        {
            run.Status = InitializationRunStatuses.Paused;
            run.PauseReason = "Paused by user.";
            if (!run.ImportCompleted)
            {
                run.ImportJobId = null;
            }

            run.ActiveAutoTagJobId = null;
            run.ActivePixivJobId = null;
            run.UpdatedAt = DateTimeOffset.UtcNow;
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        await TryCancelLinkedJobAsync(importJobIdToCancel, cancellationToken);
        await TryCancelLinkedJobAsync(autoTagJobIdToCancel, cancellationToken);
        await TryCancelLinkedJobAsync(pixivJobIdToCancel, cancellationToken);

        return await BuildRunDtoAsync(run, cancellationToken);
    }

    public async Task<InitializationRunDto?> ResumeRunAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var run = await _dbContext.LibraryInitializationRuns.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (run == null)
        {
            return null;
        }

        if (run.Status is InitializationRunStatuses.Completed or InitializationRunStatuses.Cancelled)
        {
            throw new InvalidOperationException($"Cannot resume initialization run in '{run.Status}' state.");
        }

        var now = DateTimeOffset.UtcNow;
        var hasTrackPauseOrCooldown =
            !string.IsNullOrWhiteSpace(run.PixivPausedReason) ||
            !string.IsNullOrWhiteSpace(run.AutoTagPausedReason) ||
            (run.PixivCooldownUntil.HasValue && run.PixivCooldownUntil.Value > now);

        if (run.Status != InitializationRunStatuses.Paused && !hasTrackPauseOrCooldown)
        {
            return await BuildRunDtoAsync(run, cancellationToken);
        }

        run.PauseReason = null;
        run.PixivPausedReason = null;
        run.AutoTagPausedReason = null;
        run.PixivCooldownUntil = null;
        run.Status = ResolveActivePhase(run);
        run.UpdatedAt = now;

        await _dbContext.SaveChangesAsync(cancellationToken);
        _signal.Notify();

        return await BuildRunDtoAsync(run, cancellationToken);
    }

    public async Task<InitializationRunDto?> CancelRunAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var run = await _dbContext.LibraryInitializationRuns.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (run == null)
        {
            return null;
        }

        if (run.Status is InitializationRunStatuses.Completed or InitializationRunStatuses.Cancelled)
        {
            return await BuildRunDtoAsync(run, cancellationToken);
        }

        var importJobId = run.ImportJobId;
        var autoTagJobId = run.ActiveAutoTagJobId;
        var pixivJobId = run.ActivePixivJobId;

        var now = DateTimeOffset.UtcNow;
        run.Status = InitializationRunStatuses.Cancelled;
        run.ActiveAutoTagJobId = null;
        run.ActivePixivJobId = null;
        run.CompletedAt = now;
        run.UpdatedAt = now;
        await _dbContext.SaveChangesAsync(cancellationToken);

        await TryCancelLinkedJobAsync(importJobId, cancellationToken);
        await TryCancelLinkedJobAsync(autoTagJobId, cancellationToken);
        await TryCancelLinkedJobAsync(pixivJobId, cancellationToken);

        return await BuildRunDtoAsync(run, cancellationToken);
    }

    public async Task<InitializationRunDto?> RetryFailedAsync(
        Guid id,
        RetryInitializationFailedRequest request,
        CancellationToken cancellationToken = default)
    {
        var track = (request.Track ?? "all").Trim().ToLowerInvariant();
        if (track is not ("onnx" or "pixiv" or "all"))
        {
            throw new ArgumentException("Track must be 'onnx', 'pixiv', or 'all'.");
        }

        var run = await _dbContext.LibraryInitializationRuns.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (run == null)
        {
            return null;
        }

        if (run.Status == InitializationRunStatuses.Cancelled)
        {
            throw new InvalidOperationException("Cannot retry failed items on a cancelled initialization run.");
        }

        var itemsQuery = _dbContext.LibraryInitializationItems
            .Where(i => i.RunId == id && i.Status == InitializationItemStatuses.Failed);

        if (track != "all")
        {
            itemsQuery = itemsQuery.Where(i => i.Track == track);
        }

        var resetCount = await itemsQuery.ExecuteUpdateAsync(setters => setters
            .SetProperty(i => i.Status, InitializationItemStatuses.Pending)
            .SetProperty(i => i.ErrorMessage, (string?)null)
            .SetProperty(i => i.ProcessedAt, (DateTimeOffset?)null),
            cancellationToken);

        if (resetCount > 0)
        {
            if (track is "onnx" or "all")
            {
                run.AutoTagPausedReason = null;
            }

            if (track is "pixiv" or "all")
            {
                run.PixivPausedReason = null;
                run.PixivCooldownUntil = null;
            }

            if (run.Status == InitializationRunStatuses.Completed)
            {
                run.Status = InitializationRunStatuses.Running;
                run.CompletedAt = null;
            }

            run.UpdatedAt = DateTimeOffset.UtcNow;
            await _dbContext.SaveChangesAsync(cancellationToken);
            _signal.Notify();
        }

        return await BuildRunDtoAsync(run, cancellationToken);
    }

    public Task<bool> HasActiveOrPausedRunAsync(CancellationToken cancellationToken = default)
    {
        return _dbContext.LibraryInitializationRuns
            .AsNoTracking()
            .AnyAsync(r => InitializationRunStatuses.ActiveOrPaused.Contains(r.Status), cancellationToken);
    }

    public async Task EnsureManualImportAllowedAsync(CancellationToken cancellationToken = default)
    {
        var blockingStatus = await _dbContext.LibraryInitializationRuns
            .AsNoTracking()
            .Where(r => r.Status == InitializationRunStatuses.Importing || r.Status == InitializationRunStatuses.Preparing)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => r.Status)
            .FirstOrDefaultAsync(cancellationToken);

        if (blockingStatus != null)
        {
            throw new InvalidOperationException(
                $"Manual import is blocked while library initialization is in the '{blockingStatus}' stage. Wait for pre-check to finish or cancel the run.");
        }
    }

    public async Task EnsureMissingScanAllowedAsync(CancellationToken cancellationToken = default)
    {
        var isImporting = await _dbContext.LibraryInitializationRuns
            .AsNoTracking()
            .AnyAsync(r => r.Status == InitializationRunStatuses.Importing, cancellationToken);

        if (isImporting)
        {
            throw new InvalidOperationException(
                "Missing-file scan is blocked while library initialization is in the 'importing' stage.");
        }
    }

    private async Task TryCancelLinkedJobAsync(Guid? jobId, CancellationToken cancellationToken)
    {
        if (!jobId.HasValue)
        {
            return;
        }

        try
        {
            await _jobService.CancelJobAsync(jobId.Value, cancellationToken);
        }
        catch
        {
            // Best-effort cancellation of linked jobs.
        }
    }

    private async Task<InitializationRunDto> BuildRunDtoAsync(
        LibraryInitializationRun run,
        CancellationToken cancellationToken)
    {
        var counts = await _dbContext.LibraryInitializationItems
            .AsNoTracking()
            .Where(i => i.RunId == run.Id)
            .GroupBy(i => new { i.Track, i.Status })
            .Select(g => new { g.Key.Track, g.Key.Status, Count = g.Count() })
            .ToListAsync(cancellationToken);

        string? importJobStatus = null;
        if (run.ImportJobId.HasValue)
        {
            importJobStatus = await _dbContext.BackgroundJobs
                .AsNoTracking()
                .Where(j => j.Id == run.ImportJobId.Value)
                .Select(j => j.Status)
                .FirstOrDefaultAsync(cancellationToken);
        }

        var now = DateTimeOffset.UtcNow;
        var tz = ResolveTimeZone(run.TimeZoneId, out _);
        var localNow = TimeZoneInfo.ConvertTime(now, tz);
        var isInWindow = IsHourWithinWindow(localNow.Hour, run.AutoTagWindowStartHour, run.AutoTagWindowEndHour);

        var autoTagProgress = BuildTrackProgress(
            run.EnableAutoTag,
            run.AutoTagFilteredOutCount,
            run.ActiveAutoTagJobId,
            run.AutoTagLastRunAt,
            run.AutoTagIntervalMinutes,
            run.AutoTagPausedReason,
            cooldownUntil: null,
            counts.Where(c => c.Track == InitializationTracks.Onnx));

        var pixivProgress = BuildTrackProgress(
            run.EnablePixivSync,
            run.PixivFilteredOutCount,
            run.ActivePixivJobId,
            run.PixivLastRunAt,
            run.PixivIntervalMinutes,
            run.PixivPausedReason,
            run.PixivCooldownUntil,
            counts.Where(c => c.Track == InitializationTracks.Pixiv));

        return new InitializationRunDto
        {
            Id = run.Id,
            Status = run.Status,
            TimeZoneId = run.TimeZoneId,
            TargetRoots = DeserializeTargetRoots(run.TargetRootsJson),
            RunImport = run.RunImport,
            ImportJobId = run.ImportJobId,
            ImportJobStatus = importJobStatus,
            ImportCompleted = run.ImportCompleted,
            PrecheckCompleted = run.PrecheckCompleted,
            EnableAutoTag = run.EnableAutoTag,
            AutoTagBatchSize = run.AutoTagBatchSize,
            AutoTagIntervalMinutes = run.AutoTagIntervalMinutes,
            AutoTagWindowStartHour = run.AutoTagWindowStartHour,
            AutoTagWindowEndHour = run.AutoTagWindowEndHour,
            IsInAutoTagWindow = isInWindow,
            EnablePixivSync = run.EnablePixivSync,
            PixivBatchSize = run.PixivBatchSize,
            PixivIntervalMinutes = run.PixivIntervalMinutes,
            PixivDailyQuota = run.PixivDailyQuota,
            PixivCooldownHours = run.PixivCooldownHours,
            PixivDownloadAuthorAvatars = run.PixivDownloadAuthorAvatars,
            PixivQuotaDate = run.PixivQuotaDate,
            PixivQuotaUsedToday = run.PixivQuotaUsedToday,
            PixivCooldownUntil = run.PixivCooldownUntil,
            EnableDailyAutomationOnComplete = run.EnableDailyAutomationOnComplete,
            PauseReason = run.PauseReason,
            AutoTag = autoTagProgress,
            Pixiv = pixivProgress,
            CreatedAt = run.CreatedAt,
            StartedAt = run.StartedAt,
            CompletedAt = run.CompletedAt,
            UpdatedAt = run.UpdatedAt
        };
    }

    private static InitializationTrackProgressDto BuildTrackProgress<T>(
        bool enabled,
        int filteredOut,
        Guid? activeJobId,
        DateTimeOffset? lastRunAt,
        int intervalMinutes,
        string? pausedReason,
        DateTimeOffset? cooldownUntil,
        IEnumerable<T> trackCounts) where T : class
    {
        var pending = 0;
        var succeeded = 0;
        var failed = 0;
        var skipped = 0;

        foreach (dynamic item in trackCounts)
        {
            string status = item.Status;
            int count = item.Count;
            switch (status)
            {
                case InitializationItemStatuses.Pending:
                    pending = count;
                    break;
                case InitializationItemStatuses.Succeeded:
                    succeeded = count;
                    break;
                case InitializationItemStatuses.Failed:
                    failed = count;
                    break;
                case InitializationItemStatuses.Skipped:
                    skipped = count;
                    break;
            }
        }

        DateTimeOffset? nextRunAt = null;
        if (enabled && pending > 0 && activeJobId == null && string.IsNullOrWhiteSpace(pausedReason))
        {
            var intervalNext = lastRunAt?.AddMinutes(Math.Max(1, intervalMinutes));
            if (cooldownUntil.HasValue && (!intervalNext.HasValue || cooldownUntil.Value > intervalNext.Value))
            {
                nextRunAt = cooldownUntil.Value;
            }
            else
            {
                nextRunAt = intervalNext;
            }
        }

        return new InitializationTrackProgressDto
        {
            Enabled = enabled,
            Total = pending + succeeded + failed + skipped,
            FilteredOut = filteredOut,
            Pending = pending,
            Succeeded = succeeded,
            Failed = failed,
            Skipped = skipped,
            ActiveJobId = activeJobId,
            LastRunAt = lastRunAt,
            NextRunAt = nextRunAt,
            PausedReason = pausedReason
        };
    }

    internal static List<string>? DeserializeTargetRoots(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            var list = JsonSerializer.Deserialize<List<string>>(json, JsonOptions);
            return list is { Count: > 0 } ? list : null;
        }
        catch
        {
            return null;
        }
    }

    internal static string ResolveActivePhase(LibraryInitializationRun run)
    {
        if (run.RunImport && !run.ImportCompleted)
        {
            return InitializationRunStatuses.Importing;
        }

        if (!run.PrecheckCompleted)
        {
            return InitializationRunStatuses.Preparing;
        }

        return InitializationRunStatuses.Running;
    }

    internal static TimeZoneInfo ResolveTimeZone(string? timeZoneId, out string normalizedId)
    {
        if (!string.IsNullOrWhiteSpace(timeZoneId))
        {
            var candidate = timeZoneId.Trim();
            try
            {
                var tz = TimeZoneInfo.FindSystemTimeZoneById(candidate);
                normalizedId = tz.Id;
                return tz;
            }
            catch (TimeZoneNotFoundException)
            {
                // Fall back to UTC below.
            }
            catch (InvalidTimeZoneException)
            {
                // Fall back to UTC below.
            }
        }

        normalizedId = "UTC";
        return TimeZoneInfo.Utc;
    }

    internal static bool IsHourWithinWindow(int hour, int? startHour, int? endHour)
    {
        if (!startHour.HasValue || !endHour.HasValue || startHour.Value == endHour.Value)
        {
            return true;
        }

        var start = startHour.Value;
        var end = endHour.Value;
        return start < end
            ? hour >= start && hour < end
            : hour >= start || hour < end;
    }
}
