using System.Text.Json;
using IllustrationManagerBackend.Application.Initialization;
using IllustrationManagerBackend.Application.Pixiv;
using IllustrationManagerBackend.Configuration;
using IllustrationManagerBackend.Domain;
using IllustrationManagerBackend.Infrastructure.Persistence;
using IllustrationManagerBackend.Services.Illustrations;
using IllustrationManagerBackend.Services.Initialization;
using IllustrationManagerBackend.Services.Jobs;
using IllustrationManagerBackend.Services.Paths;
using IllustrationManagerBackend.Services.Settings;
using IllustrationManagerBackend.Services.Tags;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PixivApi;

namespace IllustrationManagerBackend.Services.Pixiv;

public sealed class PixivSyncService : IPixivSyncService
{
    private const int MaxRecordedErrors = 50;
    private const string PlatformName = "pixiv";

    private readonly AppDbContext _dbContext;
    private readonly IIllustrationQueryService _queryService;
    private readonly IPixivTokenStore _tokenStore;
    private readonly PixivAppApiClient _appApiClient;
    private readonly IThumbnailPathService _thumbnailPathService;
    private readonly ITagGlossaryService _glossaryService;
    private readonly IRuntimeSettingsService _runtimeSettings;
    private readonly StorageOptions _storageOptions;
    private readonly IInitializationReconciler _initReconciler;
    private readonly ILogger<PixivSyncService> _logger;

    public PixivSyncService(
        AppDbContext dbContext,
        IIllustrationQueryService queryService,
        IPixivTokenStore tokenStore,
        PixivAppApiClient appApiClient,
        IThumbnailPathService thumbnailPathService,
        ITagGlossaryService glossaryService,
        IRuntimeSettingsService runtimeSettings,
        IOptions<StorageOptions> storageOptions,
        IInitializationReconciler initReconciler,
        ILogger<PixivSyncService> logger)
    {
        _dbContext = dbContext;
        _queryService = queryService;
        _tokenStore = tokenStore;
        _appApiClient = appApiClient;
        _thumbnailPathService = thumbnailPathService;
        _glossaryService = glossaryService;
        _runtimeSettings = runtimeSettings;
        _storageOptions = storageOptions.Value;
        _initReconciler = initReconciler;
        _logger = logger;
    }

    private PixivOptions _options => _runtimeSettings.GetEffectivePixiv();

    public async Task<PixivStatusDto> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        var authInfo = await _tokenStore.GetAuthInfoAsync(cancellationToken);

        var activeCount = await _dbContext.Illustrations
            .LongCountAsync(i => !i.IsDeleted, cancellationToken);

        var statusCounts = await _dbContext.IllustrationExternalSources
            .AsNoTracking()
            .Where(s => s.Platform == PlatformName && !s.Illustration.IsDeleted)
            .GroupBy(s => s.SyncStatus)
            .Select(g => new { Status = g.Key, Count = g.LongCount() })
            .ToListAsync(cancellationToken);

        var countMap = statusCounts.ToDictionary(x => x.Status, x => x.Count, StringComparer.OrdinalIgnoreCase);
        var syncedCount = countMap.GetValueOrDefault("synced");
        var deletedOnSourceCount = countMap.GetValueOrDefault("deleted_on_source");
        var notMatchedCount = countMap.GetValueOrDefault("not_matched");
        var failedCount = countMap.GetValueOrDefault("failed");
        var pendingOrUnsyncedCount = Math.Max(0L, activeCount - syncedCount - deletedOnSourceCount - notMatchedCount);

        return new PixivStatusDto
        {
            Enabled = _options.Enabled,
            IsConfigured = _options.Enabled && authInfo.HasRefreshToken,
            TokenSource = authInfo.TokenSource,
            AccountUserId = authInfo.UserId,
            AccountUserName = authInfo.UserName,
            ProxyConfigured = !string.IsNullOrWhiteSpace(_options.ProxyUrl),
            AcceptLanguage = string.IsNullOrWhiteSpace(_options.AcceptLanguage) ? "zh-cn" : _options.AcceptLanguage,
            DownloadAuthorAvatars = _options.DownloadAuthorAvatars,
            SyncTags = _options.SyncTags,
            ActiveIllustrations = activeCount,
            SyncedCount = syncedCount,
            PendingOrUnsyncedCount = pendingOrUnsyncedCount,
            DeletedOnSourceCount = deletedOnSourceCount,
            NotMatchedCount = notMatchedCount,
            FailedCount = failedCount
        };
    }

    public async Task<BindPixivResultDto?> BindAndOptionallySyncAsync(
        Guid illustrationId,
        BindPixivRequest request,
        CancellationToken cancellationToken = default)
    {
        var parsed = PixivFilenameParser.ParseManualInput(request.PidOrUrl);
        if (parsed == null)
        {
            throw new ArgumentException("Could not parse a valid Pixiv artwork ID or URL.", nameof(request.PidOrUrl));
        }

        var illustration = await _dbContext.Illustrations
            .Include(i => i.Files)
            .FirstOrDefaultAsync(i => i.Id == illustrationId && !i.IsDeleted, cancellationToken);

        if (illustration == null)
        {
            return null;
        }

        var pageIndex = request.PageIndex ?? parsed.PageIndex;
        await UpsertPendingExternalSourceAsync(illustration.Id, parsed.Pid, pageIndex, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var syncStatus = "pending";
        var synced = false;
        string? message = null;

        if (request.SyncNow)
        {
            var authInfo = await _tokenStore.GetAuthInfoAsync(cancellationToken);
            if (!_options.Enabled || !authInfo.HasRefreshToken)
            {
                message = "Pixiv PID bound, but Pixiv refresh token is not configured for immediate sync.";
            }
            else
            {
                var clientOptions = _options.ToClientOptions();
                var fetch = await FetchIllustWithRetryAsync(parsed.Pid, clientOptions, cancellationToken);

                if (fetch.Kind == PixivApiResultKind.Success && fetch.Illust != null)
                {
                    var tagCache = await LoadTagCacheAsync(cancellationToken);
                    var avatarCache = new Dictionary<string, string?>(StringComparer.Ordinal);
                    var result = new PixivSyncJobResultDto();

                    var mainFile = illustration.Files.OrderBy(f => f.LastModified).FirstOrDefault();
                    await ApplyIllustMetadataToCandidateAsync(
                        new SyncCandidate(illustration.Id, illustration.Title, mainFile?.FileName, mainFile?.FilePath, parsed.Pid, pageIndex),
                        fetch.Illust,
                        fetch.RawIllustJson,
                        _options.DownloadAuthorAvatars,
                        clientOptions,
                        tagCache,
                        avatarCache,
                        result,
                        cancellationToken);

                    syncStatus = "synced";
                    synced = true;
                    await _initReconciler.ReconcileItemAsync(
                        null,
                        illustration.Id,
                        InitializationTracks.Pixiv,
                        InitializationItemStatuses.Succeeded,
                        null,
                        incrementAttempt: true,
                        cancellationToken);
                }
                else if (fetch.Kind == PixivApiResultKind.NotFoundOrDeleted)
                {
                    message = fetch.ErrorMessage ?? "Artwork not found or deleted on Pixiv.";
                    await MarkSourceStatusAsync(illustration.Id, parsed.Pid, pageIndex, "deleted_on_source", null, message, cancellationToken);
                    syncStatus = "deleted_on_source";
                    await _initReconciler.ReconcileItemAsync(
                        null,
                        illustration.Id,
                        InitializationTracks.Pixiv,
                        InitializationItemStatuses.Skipped,
                        message,
                        incrementAttempt: true,
                        cancellationToken);
                }
                else
                {
                    message = fetch.ErrorMessage ?? "Failed to fetch metadata from Pixiv.";
                    await MarkSourceStatusAsync(illustration.Id, parsed.Pid, pageIndex, "failed", null, message, cancellationToken);
                    syncStatus = "failed";
                    await _initReconciler.ReconcileItemAsync(
                        null,
                        illustration.Id,
                        InitializationTracks.Pixiv,
                        InitializationItemStatuses.Failed,
                        message,
                        incrementAttempt: true,
                        cancellationToken);
                }
            }
        }

        _dbContext.ChangeTracker.Clear();
        var detail = await _queryService.GetIllustrationByIdAsync(illustrationId, includeDeleted: false, cancellationToken);

        return new BindPixivResultDto
        {
            Illustration = detail!,
            Synced = synced,
            SyncStatus = syncStatus,
            Message = message
        };
    }

    public async Task<PixivSyncJobResultDto> RunSyncAsync(
        RunPixivSyncJobRequest request,
        IJobProgressReporter? progressReporter = null,
        CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled)
        {
            throw new InvalidOperationException("Pixiv synchronization is disabled in configuration.");
        }

        var authInfo = await _tokenStore.GetAuthInfoAsync(cancellationToken);
        if (!authInfo.HasRefreshToken)
        {
            throw new InvalidOperationException("Pixiv refresh token is not configured.");
        }

        var result = new PixivSyncJobResultDto();
        var query = _dbContext.Illustrations
            .AsNoTracking()
            .Where(i => !i.IsDeleted);

        if (request.IllustrationIds is { Count: > 0 })
        {
            var targetIds = request.IllustrationIds.Distinct().ToList();
            query = query.Where(i => targetIds.Contains(i.Id));
        }
        else
        {
            if (!request.ForceResync)
            {
                query = query.Where(i => !i.ExternalSources.Any(s => s.Platform == PlatformName && s.SyncStatus == "synced"));
            }

            if (!request.IncludeDeletedOnSource)
            {
                query = query.Where(i => !i.ExternalSources.Any(s => s.Platform == PlatformName && s.SyncStatus == "deleted_on_source"));
            }

            if (!request.IncludeNotMatched)
            {
                query = query.Where(i => !i.ExternalSources.Any(s => s.Platform == PlatformName && s.SyncStatus == "not_matched"));
            }

            if (!request.RetryFailed)
            {
                query = query.Where(i => !i.ExternalSources.Any(s => s.Platform == PlatformName && s.SyncStatus == "failed"));
            }
        }

        query = query.OrderByDescending(i => i.CreatedAt);
        if (request.MaxItems is > 0 && request.IllustrationIds is not { Count: > 0 })
        {
            query = query.Take(request.MaxItems.Value);
        }

        var rows = await query
            .Select(i => new
            {
                i.Id,
                i.Title,
                MainFile = i.Files
                    .OrderBy(f => f.LastModified)
                    .Select(f => new { f.FileName, f.FilePath })
                    .FirstOrDefault(),
                PixivSource = i.ExternalSources
                    .Where(s => s.Platform == PlatformName)
                    .Select(s => new { s.ExternalId, s.PageIndex, s.SyncStatus })
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        result.TotalCandidateIllustrations = rows.Count;

        if (progressReporter != null)
        {
            await progressReporter.ReportAsync(
                new JobProgressSnapshot(rows.Count, 0, 0, 0, 0, null),
                force: true,
                cancellationToken);
        }

        if (rows.Count == 0)
        {
            return result;
        }

        var pidGroups = new Dictionary<string, List<SyncCandidate>>(StringComparer.Ordinal);
        var unmatchedRows = new List<(Guid IllustrationId, string Label)>();

        foreach (var row in rows)
        {
            var existingPid = row.PixivSource != null &&
                              !string.IsNullOrWhiteSpace(row.PixivSource.ExternalId) &&
                              !string.Equals(row.PixivSource.SyncStatus, "not_matched", StringComparison.OrdinalIgnoreCase)
                ? row.PixivSource.ExternalId.Trim()
                : null;

            if (existingPid != null)
            {
                if (!pidGroups.TryGetValue(existingPid, out var list))
                {
                    list = new List<SyncCandidate>();
                    pidGroups[existingPid] = list;
                }
                list.Add(new SyncCandidate(
                    row.Id,
                    row.Title,
                    row.MainFile?.FileName,
                    row.MainFile?.FilePath,
                    existingPid,
                    row.PixivSource?.PageIndex));
                continue;
            }

            var parsed = PixivFilenameParser.ParseFromPath(row.MainFile?.FilePath, _options.CustomFilenamePatterns);
            if (parsed == null)
            {
                unmatchedRows.Add((row.Id, row.MainFile?.FilePath ?? row.Id.ToString()));
                continue;
            }

            if (!pidGroups.TryGetValue(parsed.Pid, out var pidList))
            {
                pidList = new List<SyncCandidate>();
                pidGroups[parsed.Pid] = pidList;
            }
            pidList.Add(new SyncCandidate(
                row.Id,
                row.Title,
                row.MainFile?.FileName,
                row.MainFile?.FilePath,
                parsed.Pid,
                parsed.PageIndex));
        }

        // Persist unmatched records cleanly in small batches.
        foreach (var unmatched in unmatchedRows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            const string unmatchedReason = "Filename did not match Pixiv PID pattern.";
            await MarkSourceStatusAsync(unmatched.IllustrationId, string.Empty, null, "not_matched", null, unmatchedReason, cancellationToken);
            await _initReconciler.ReconcileItemAsync(
                request.InitializationRunId,
                unmatched.IllustrationId,
                InitializationTracks.Pixiv,
                InitializationItemStatuses.Skipped,
                unmatchedReason,
                incrementAttempt: true,
                cancellationToken);
            result.NotMatchedIllustrations++;
            result.SkippedIllustrations++;
            result.ProcessedIllustrations++;
            _dbContext.ChangeTracker.Clear();

            if (progressReporter != null)
            {
                await progressReporter.ReportAsync(
                    new JobProgressSnapshot(
                        result.TotalCandidateIllustrations,
                        result.ProcessedIllustrations,
                        result.SyncedIllustrations,
                        result.FailedIllustrations,
                        result.SkippedIllustrations,
                        unmatched.Label),
                    force: false,
                    cancellationToken);
            }
        }

        result.UniquePidsRequested = 0;
        if (pidGroups.Count == 0)
        {
            await ReportFinalProgressAsync(progressReporter, result, cancellationToken);
            return result;
        }

        var tagCache = _options.SyncTags
            ? await LoadTagCacheAsync(cancellationToken)
            : new Dictionary<string, CachedTagInfo>(StringComparer.Ordinal);
        var avatarCache = new Dictionary<string, string?>(StringComparer.Ordinal);
        var clientOptions = _options.ToClientOptions();
        var downloadAvatars = request.DownloadAuthorAvatars ?? _options.DownloadAuthorAvatars;
        var consecutiveFailures = 0;
        var isFirstRequest = true;

        foreach (var (pid, candidates) in pidGroups)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!isFirstRequest)
            {
                await DelayBetweenRequestsAsync(cancellationToken);
            }
            isFirstRequest = false;

            result.UniquePidsRequested++;
            var label = $"pixiv:{pid}";
            try
            {
                var fetch = await FetchIllustWithRetryAsync(pid, clientOptions, cancellationToken);

                if (fetch.Kind == PixivApiResultKind.AuthFailed)
                {
                    var reason = fetch.ErrorMessage ?? "Pixiv authentication failed.";
                    // Keep checklist items pending on AuthFailed so resuming after token refresh retries cleanly.
                    result.StoppedEarlyReason = reason;
                    break;
                }

                if (fetch.Kind == PixivApiResultKind.NotFoundOrDeleted)
                {
                    consecutiveFailures = 0;
                    var deletedReason = fetch.ErrorMessage ?? "Deleted or not found on Pixiv.";
                    foreach (var candidate in candidates)
                    {
                        await MarkSourceStatusAsync(candidate.IllustrationId, pid, candidate.PageIndex, "deleted_on_source", null, deletedReason, cancellationToken);
                        await _initReconciler.ReconcileItemAsync(
                            request.InitializationRunId,
                            candidate.IllustrationId,
                            InitializationTracks.Pixiv,
                            InitializationItemStatuses.Skipped,
                            deletedReason,
                            incrementAttempt: true,
                            cancellationToken);
                        result.DeletedOnSourceIllustrations++;
                        result.SkippedIllustrations++;
                        result.ProcessedIllustrations++;
                    }
                    continue;
                }

                if (fetch.Kind != PixivApiResultKind.Success || fetch.Illust == null)
                {
                    consecutiveFailures++;
                    var reason = fetch.ErrorMessage ?? $"Pixiv returned {fetch.Kind}.";
                    foreach (var candidate in candidates)
                    {
                        await MarkSourceStatusAsync(candidate.IllustrationId, pid, candidate.PageIndex, "failed", null, reason, cancellationToken);
                        await _initReconciler.ReconcileItemAsync(
                            request.InitializationRunId,
                            candidate.IllustrationId,
                            InitializationTracks.Pixiv,
                            InitializationItemStatuses.Failed,
                            reason,
                            incrementAttempt: true,
                            cancellationToken);
                        RecordFailure(result, candidate.IllustrationId, label, reason);
                        result.ProcessedIllustrations++;
                    }

                    if (consecutiveFailures >= Math.Max(1, _options.MaxConsecutiveFailures))
                    {
                        result.StoppedEarlyReason = $"Stopped early after {consecutiveFailures} consecutive Pixiv API failures. Last error: {reason}";
                        break;
                    }
                    continue;
                }

                consecutiveFailures = 0;

                foreach (var candidate in candidates)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        await ApplyIllustMetadataToCandidateAsync(
                            candidate,
                            fetch.Illust,
                            fetch.RawIllustJson,
                            downloadAvatars,
                            clientOptions,
                            tagCache,
                            avatarCache,
                            result,
                            cancellationToken);
                        await _initReconciler.ReconcileItemAsync(
                            request.InitializationRunId,
                            candidate.IllustrationId,
                            InitializationTracks.Pixiv,
                            InitializationItemStatuses.Succeeded,
                            null,
                            incrementAttempt: true,
                            cancellationToken);
                        result.SyncedIllustrations++;
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Failed to apply Pixiv metadata for illustration {IllustrationId} (pid {Pid})", candidate.IllustrationId, pid);
                        await MarkSourceStatusAsync(candidate.IllustrationId, pid, candidate.PageIndex, "failed", null, ex.Message, cancellationToken);
                        await _initReconciler.ReconcileItemAsync(
                            request.InitializationRunId,
                            candidate.IllustrationId,
                            InitializationTracks.Pixiv,
                            InitializationItemStatuses.Failed,
                            ex.Message,
                            incrementAttempt: true,
                            cancellationToken);
                        RecordFailure(result, candidate.IllustrationId, candidate.FilePath ?? label, ex.Message);
                    }
                    finally
                    {
                        result.ProcessedIllustrations++;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                consecutiveFailures++;
                _logger.LogWarning(ex, "Unexpected error syncing Pixiv pid {Pid}", pid);
                foreach (var candidate in candidates)
                {
                    await MarkSourceStatusAsync(candidate.IllustrationId, pid, candidate.PageIndex, "failed", null, ex.Message, cancellationToken);
                    await _initReconciler.ReconcileItemAsync(
                        request.InitializationRunId,
                        candidate.IllustrationId,
                        InitializationTracks.Pixiv,
                        InitializationItemStatuses.Failed,
                        ex.Message,
                        incrementAttempt: true,
                        cancellationToken);
                    RecordFailure(result, candidate.IllustrationId, label, ex.Message);
                    result.ProcessedIllustrations++;
                }

                if (consecutiveFailures >= Math.Max(1, _options.MaxConsecutiveFailures))
                {
                    result.StoppedEarlyReason = $"Stopped early after {consecutiveFailures} consecutive errors. Last error: {ex.Message}";
                    break;
                }
            }
            finally
            {
                _dbContext.ChangeTracker.Clear();
                if (progressReporter != null)
                {
                    await progressReporter.ReportAsync(
                        new JobProgressSnapshot(
                            result.TotalCandidateIllustrations,
                            result.ProcessedIllustrations,
                            result.SyncedIllustrations,
                            result.FailedIllustrations,
                            result.SkippedIllustrations,
                            label),
                        force: false,
                        cancellationToken);
                }
            }
        }

        await ReportFinalProgressAsync(progressReporter, result, cancellationToken);
        return result;
    }

    private async Task<PixivIllustFetchResult> FetchIllustWithRetryAsync(
        string pid,
        PixivClientOptions clientOptions,
        CancellationToken cancellationToken)
    {
        var maxRateLimitRetries = Math.Clamp(_options.MaxRetriesOnRateLimit, 0, 5);
        var authRetried = false;

        for (var attempt = 0; attempt <= maxRateLimitRetries; attempt++)
        {
            var accessToken = await _tokenStore.GetAccessTokenAsync(cancellationToken);
            var fetch = await _appApiClient.GetIllustDetailAsync(pid, accessToken, clientOptions, cancellationToken);

            if (fetch.Kind == PixivApiResultKind.AuthFailed && !authRetried)
            {
                authRetried = true;
                _tokenStore.InvalidateAccessToken();
                attempt--;
                continue;
            }

            if (fetch.Kind == PixivApiResultKind.RateLimited && attempt < maxRateLimitRetries)
            {
                var delay = fetch.RetryAfter ?? TimeSpan.FromSeconds(30 * Math.Pow(2, attempt));
                if (delay > TimeSpan.FromMinutes(3))
                {
                    delay = TimeSpan.FromMinutes(3);
                }
                _logger.LogWarning("Pixiv API rate limited (429) on pid {Pid}. Waiting {Seconds}s before retry.", pid, (int)delay.TotalSeconds);
                await Task.Delay(delay, cancellationToken);
                continue;
            }

            return fetch;
        }

        return new PixivIllustFetchResult(PixivApiResultKind.RateLimited, ErrorMessage: "Pixiv rate limit retries exhausted.");
    }

    private async Task ApplyIllustMetadataToCandidateAsync(
        SyncCandidate candidate,
        PixivIllustDto illust,
        string? rawIllustJson,
        bool downloadAvatars,
        PixivClientOptions clientOptions,
        Dictionary<string, CachedTagInfo> tagCache,
        Dictionary<string, string?> avatarCache,
        PixivSyncJobResultDto result,
        CancellationToken cancellationToken)
    {
        var illustration = await _dbContext.Illustrations
            .Include(i => i.ExternalSources)
            .Include(i => i.IllustrationTags)
            .Include(i => i.IllustrationAuthors)
            .FirstOrDefaultAsync(i => i.Id == candidate.IllustrationId, cancellationToken);

        if (illustration == null || illustration.IsDeleted)
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        var pidStr = illust.Id.ToString();
        var sourceUrl = $"https://www.pixiv.net/artworks/{pidStr}";

        var source = illustration.ExternalSources.FirstOrDefault(s => s.Platform == PlatformName);
        if (source == null)
        {
            source = new IllustrationExternalSource
            {
                Id = Guid.NewGuid(),
                IllustrationId = illustration.Id,
                Platform = PlatformName,
                ExternalId = pidStr
            };
            _dbContext.IllustrationExternalSources.Add(source);
        }

        source.ExternalId = pidStr;
        source.PageIndex = candidate.PageIndex ?? (illust.PageCount <= 1 ? 0 : null);
        source.SourceUrl = sourceUrl;
        source.OriginalTitle = illust.Title;
        source.OriginalCaption = illust.Caption;
        source.PublishedAt = illust.CreateDate?.ToUniversalTime();
        source.XRestrict = illust.XRestrict;
        source.SyncStatus = "synced";
        source.SyncedAt = now;
        source.LastError = null;
        source.RawMetadataJson = rawIllustJson;

        if (!string.IsNullOrWhiteSpace(illust.Title))
        {
            var defaultTitle = string.IsNullOrWhiteSpace(candidate.FileName)
                ? null
                : Path.GetFileNameWithoutExtension(candidate.FileName);

            if (string.IsNullOrWhiteSpace(illustration.Title) ||
                (!string.IsNullOrWhiteSpace(defaultTitle) &&
                 string.Equals(illustration.Title.Trim(), defaultTitle.Trim(), StringComparison.OrdinalIgnoreCase)))
            {
                illustration.Title = illust.Title.Trim();
            }
        }

        if (illust.XRestrict >= 1)
        {
            illustration.Rating = "explicit";
        }
        else if (string.IsNullOrWhiteSpace(illustration.Rating))
        {
            illustration.Rating = "general";
        }

        if (illust.User != null && illust.User.Id > 0)
        {
            await UpsertAndLinkAuthorAsync(
                illustration,
                illust.User,
                downloadAvatars,
                clientOptions,
                avatarCache,
                result,
                now,
                cancellationToken);
        }

        if (_options.SyncTags && illust.Tags.Count > 0)
        {
            await UpsertAndLinkTagsAsync(
                illustration,
                illust.Tags,
                tagCache,
                result,
                now,
                cancellationToken);
        }

        illustration.UpdatedAt = now;
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task UpsertAndLinkAuthorAsync(
        Illustration illustration,
        PixivUserDto pixivUser,
        bool downloadAvatars,
        PixivClientOptions clientOptions,
        Dictionary<string, string?> avatarCache,
        PixivSyncJobResultDto result,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var externalUserId = pixivUser.Id.ToString();
        var profileUrl = $"https://www.pixiv.net/users/{externalUserId}";
        var displayName = string.IsNullOrWhiteSpace(pixivUser.Name) ? $"pixiv_{externalUserId}" : pixivUser.Name.Trim();

        var externalAccount = await _dbContext.AuthorExternalAccounts
            .Include(a => a.Author)
            .FirstOrDefaultAsync(a => a.Platform == PlatformName && a.ExternalUserId == externalUserId, cancellationToken);

        Author author;
        if (externalAccount != null)
        {
            author = externalAccount.Author;
            externalAccount.ExternalAccount = pixivUser.Account;
            externalAccount.DisplayName = displayName;
            externalAccount.ProfileUrl = profileUrl;
            externalAccount.SyncedAt = now;
        }
        else
        {
            var sameNameAuthor = await _dbContext.Authors
                .Include(a => a.ExternalAccounts)
                .FirstOrDefaultAsync(a => a.Name == displayName, cancellationToken);

            if (sameNameAuthor != null && !sameNameAuthor.ExternalAccounts.Any(ea => ea.Platform == PlatformName))
            {
                author = sameNameAuthor;
            }
            else
            {
                var safeName = sameNameAuthor == null
                    ? displayName
                    : $"{displayName} (pixiv:{externalUserId})";

                author = new Author
                {
                    Id = Guid.NewGuid(),
                    Name = safeName,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                _dbContext.Authors.Add(author);
                result.AuthorsCreated++;
            }

            _dbContext.AuthorExternalAccounts.Add(new AuthorExternalAccount
            {
                Id = Guid.NewGuid(),
                AuthorId = author.Id,
                Platform = PlatformName,
                ExternalUserId = externalUserId,
                ExternalAccount = pixivUser.Account,
                DisplayName = displayName,
                ProfileUrl = profileUrl,
                SyncedAt = now
            });
        }

        if (downloadAvatars)
        {
            var avatarPath = await EnsureAuthorAvatarAsync(
                externalUserId,
                pixivUser.ProfileImageUrls?.Medium,
                clientOptions,
                avatarCache,
                result,
                cancellationToken);

            if (!string.IsNullOrWhiteSpace(avatarPath) && !string.Equals(author.AvatarPath, avatarPath, StringComparison.Ordinal))
            {
                author.AvatarPath = avatarPath;
                author.UpdatedAt = now;
            }
        }

        if (!illustration.IllustrationAuthors.Any(ia => ia.AuthorId == author.Id))
        {
            _dbContext.IllustrationAuthors.Add(new IllustrationAuthor
            {
                IllustrationId = illustration.Id,
                AuthorId = author.Id
            });
            result.AuthorsLinked++;
        }
    }

    private async Task<string?> EnsureAuthorAvatarAsync(
        string externalUserId,
        string? avatarUrl,
        PixivClientOptions clientOptions,
        Dictionary<string, string?> avatarCache,
        PixivSyncJobResultDto result,
        CancellationToken cancellationToken)
    {
        if (avatarCache.TryGetValue(externalUserId, out var cachedPath))
        {
            return cachedPath;
        }

        if (string.IsNullOrWhiteSpace(avatarUrl) ||
            avatarUrl.Contains("no_profile", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(_storageOptions.ResolveDataRoot()))
        {
            avatarCache[externalUserId] = null;
            return null;
        }

        var ext = InferImageExtension(avatarUrl);
        var relPath = $"avatars/pixiv/{externalUserId}{ext}";
        var physicalPath = _thumbnailPathService.GetDataPhysicalPath(relPath);

        if (File.Exists(physicalPath))
        {
            avatarCache[externalUserId] = relPath;
            return relPath;
        }

        try
        {
            var (bytes, contentType) = await _appApiClient.DownloadImageBytesAsync(
                avatarUrl,
                clientOptions,
                cancellationToken: cancellationToken);

            if (bytes.Length == 0)
            {
                avatarCache[externalUserId] = null;
                return null;
            }

            if (contentType != null)
            {
                var contentExt = contentType.ToLowerInvariant() switch
                {
                    "image/png" => ".png",
                    "image/webp" => ".webp",
                    "image/gif" => ".gif",
                    _ => ext
                };
                if (contentExt != ext)
                {
                    relPath = $"avatars/pixiv/{externalUserId}{contentExt}";
                    physicalPath = _thumbnailPathService.GetDataPhysicalPath(relPath);
                }
            }

            var dir = Path.GetDirectoryName(physicalPath);
            if (!string.IsNullOrWhiteSpace(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var tempPath = $"{physicalPath}.{Guid.NewGuid():N}.tmp";
            await File.WriteAllBytesAsync(tempPath, bytes, cancellationToken);
            File.Move(tempPath, physicalPath, overwrite: true);

            result.AvatarsDownloaded++;
            avatarCache[externalUserId] = relPath;
            return relPath;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to download Pixiv avatar for user {ExternalUserId}", externalUserId);
            avatarCache[externalUserId] = null;
            return null;
        }
    }

    private async Task UpsertAndLinkTagsAsync(
        Illustration illustration,
        IReadOnlyList<PixivTagDto> pixivTags,
        Dictionary<string, CachedTagInfo> tagCache,
        PixivSyncJobResultDto result,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var langKey = ResolveDisplayLanguageKey(_options.AcceptLanguage);
        var existingJoinMap = illustration.IllustrationTags.ToDictionary(it => it.TagId);

        foreach (var pixivTag in pixivTags)
        {
            var trimmedName = pixivTag.Name.Trim();
            if (string.IsNullOrEmpty(trimmedName))
            {
                continue;
            }

            var normalizedName = trimmedName.ToLowerInvariant();
            var translated = string.IsNullOrWhiteSpace(pixivTag.TranslatedName) ? null : pixivTag.TranslatedName.Trim();

            Guid tagId;
            if (!tagCache.TryGetValue(normalizedName, out var cachedTag))
            {
                var displayJson = MergeDisplayNamesJson(null, langKey, translated);
                displayJson = _glossaryService.EnrichDisplayNamesJson(trimmedName, displayJson);
                var newTag = new Tag
                {
                    Id = Guid.NewGuid(),
                    Name = trimmedName,
                    NormalizedName = normalizedName,
                    Category = "pixiv",
                    DisplayNamesJson = displayJson
                };
                _dbContext.Tags.Add(newTag);
                cachedTag = new CachedTagInfo(newTag.Id, newTag.Category, displayJson);
                tagCache[normalizedName] = cachedTag;
                result.NewTagsCreated++;
                tagId = newTag.Id;
            }
            else
            {
                tagId = cachedTag.Id;
                var updatedJson = MergeDisplayNamesJson(cachedTag.DisplayNamesJson, langKey, translated);
                if (!string.Equals(updatedJson, cachedTag.DisplayNamesJson, StringComparison.Ordinal))
                {
                    await _dbContext.Tags
                        .Where(t => t.Id == tagId)
                        .ExecuteUpdateAsync(setters => setters.SetProperty(t => t.DisplayNamesJson, updatedJson), cancellationToken);
                    tagCache[normalizedName] = cachedTag with { DisplayNamesJson = updatedJson };
                }
            }

            if (existingJoinMap.TryGetValue(tagId, out var existingJoin))
            {
                if (existingJoin.IsRejected || string.Equals(existingJoin.Source, "manual", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (string.Equals(existingJoin.Source, "ai", StringComparison.OrdinalIgnoreCase))
                {
                    existingJoin.Source = "pixiv";
                    existingJoin.Provider = PlatformName;
                    existingJoin.ModelVersion = null;
                    existingJoin.Confidence = null;
                }
                continue;
            }

            var newJoin = new IllustrationTag
            {
                IllustrationId = illustration.Id,
                TagId = tagId,
                Source = "pixiv",
                Provider = PlatformName,
                IsRejected = false,
                CreatedAt = now
            };
            _dbContext.IllustrationTags.Add(newJoin);
            existingJoinMap[tagId] = newJoin;
            result.TagLinksAdded++;
        }
    }

    private async Task UpsertPendingExternalSourceAsync(
        Guid illustrationId,
        string pid,
        int? pageIndex,
        CancellationToken cancellationToken)
    {
        var source = await _dbContext.IllustrationExternalSources
            .FirstOrDefaultAsync(s => s.IllustrationId == illustrationId && s.Platform == PlatformName, cancellationToken);

        var sourceUrl = $"https://www.pixiv.net/artworks/{pid}";
        if (source == null)
        {
            _dbContext.IllustrationExternalSources.Add(new IllustrationExternalSource
            {
                Id = Guid.NewGuid(),
                IllustrationId = illustrationId,
                Platform = PlatformName,
                ExternalId = pid,
                PageIndex = pageIndex,
                SourceUrl = sourceUrl,
                SyncStatus = "pending"
            });
        }
        else
        {
            source.ExternalId = pid;
            source.PageIndex = pageIndex;
            source.SourceUrl = sourceUrl;
            source.SyncStatus = "pending";
        }
    }

    private async Task MarkSourceStatusAsync(
        Guid illustrationId,
        string externalId,
        int? pageIndex,
        string status,
        string? sourceUrl,
        string? lastError = null,
        CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        var source = await _dbContext.IllustrationExternalSources
            .FirstOrDefaultAsync(s => s.IllustrationId == illustrationId && s.Platform == PlatformName, cancellationToken);

        var resolvedUrl = sourceUrl ?? (!string.IsNullOrWhiteSpace(externalId) ? $"https://www.pixiv.net/artworks/{externalId}" : null);
        var truncatedError = string.IsNullOrWhiteSpace(lastError)
            ? null
            : lastError.Trim().Length > 950
                ? lastError.Trim()[..950]
                : lastError.Trim();

        if (source == null)
        {
            _dbContext.IllustrationExternalSources.Add(new IllustrationExternalSource
            {
                Id = Guid.NewGuid(),
                IllustrationId = illustrationId,
                Platform = PlatformName,
                ExternalId = externalId,
                PageIndex = pageIndex,
                SourceUrl = resolvedUrl,
                SyncStatus = status,
                SyncedAt = now,
                LastError = truncatedError
            });
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(externalId))
            {
                source.ExternalId = externalId;
            }
            if (pageIndex.HasValue)
            {
                source.PageIndex = pageIndex;
            }
            if (!string.IsNullOrWhiteSpace(resolvedUrl))
            {
                source.SourceUrl = resolvedUrl;
            }
            source.SyncStatus = status;
            source.SyncedAt = now;
            source.LastError = truncatedError;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task<Dictionary<string, CachedTagInfo>> LoadTagCacheAsync(CancellationToken cancellationToken)
    {
        return await _dbContext.Tags
            .AsNoTracking()
            .Select(t => new { t.NormalizedName, t.Id, t.Category, t.DisplayNamesJson })
            .ToDictionaryAsync(
                t => t.NormalizedName,
                t => new CachedTagInfo(t.Id, t.Category, t.DisplayNamesJson),
                cancellationToken);
    }

    private async Task DelayBetweenRequestsAsync(CancellationToken cancellationToken)
    {
        var min = Math.Max(0, _options.MinDelayMs);
        var max = Math.Max(min, _options.MaxDelayMs);
        if (max <= 0)
        {
            return;
        }

        var delayMs = min == max ? min : Random.Shared.Next(min, max + 1);
        await Task.Delay(delayMs, cancellationToken);
    }

    private static async Task ReportFinalProgressAsync(
        IJobProgressReporter? progressReporter,
        PixivSyncJobResultDto result,
        CancellationToken cancellationToken)
    {
        if (progressReporter != null)
        {
            await progressReporter.ReportAsync(
                new JobProgressSnapshot(
                    result.TotalCandidateIllustrations,
                    result.ProcessedIllustrations,
                    result.SyncedIllustrations,
                    result.FailedIllustrations,
                    result.SkippedIllustrations,
                    null),
                force: true,
                cancellationToken);
        }
    }

    private static void RecordFailure(PixivSyncJobResultDto result, Guid illustrationId, string itemKey, string reason)
    {
        result.FailedIllustrations++;
        if (result.Errors.Count < MaxRecordedErrors)
        {
            result.Errors.Add(new PixivSyncItemError
            {
                IllustrationId = illustrationId,
                ItemKey = itemKey,
                Reason = reason
            });
        }
    }

    private static string ResolveDisplayLanguageKey(string? acceptLanguage)
    {
        if (string.IsNullOrWhiteSpace(acceptLanguage))
        {
            return "zh-CN";
        }

        return acceptLanguage.Trim().StartsWith("zh", StringComparison.OrdinalIgnoreCase)
            ? "zh-CN"
            : acceptLanguage.Trim();
    }

    private static string? MergeDisplayNamesJson(string? existingJson, string langKey, string? translatedName)
    {
        if (string.IsNullOrWhiteSpace(translatedName))
        {
            return existingJson;
        }

        var (updated, _) = TagDisplayNameCodec.Merge(
            existingJson,
            new Dictionary<string, string> { [langKey] = translatedName },
            incomingAliases: null,
            overwriteExisting: false,
            overwriteManual: false);

        return updated;
    }

    private static string InferImageExtension(string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            var ext = Path.GetExtension(uri.AbsolutePath).ToLowerInvariant();
            if (ext is ".jpg" or ".jpeg" or ".png" or ".webp" or ".gif")
            {
                return ext;
            }
        }

        return ".jpg";
    }

    private sealed record CachedTagInfo(Guid Id, string? Category, string? DisplayNamesJson);
    private sealed record SyncCandidate(Guid IllustrationId, string? Title, string? FileName, string? FilePath, string Pid, int? PageIndex);
}
