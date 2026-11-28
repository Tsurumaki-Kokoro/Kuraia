using IllustrationManagerBackend.Application.Illustrations;

namespace IllustrationManagerBackend.Application.Pixiv;

public sealed class PixivStatusDto
{
    public bool Enabled { get; set; }
    public bool IsConfigured { get; set; }
    public string TokenSource { get; set; } = "none";
    public string? AccountUserId { get; set; }
    public string? AccountUserName { get; set; }
    public bool ProxyConfigured { get; set; }
    public string AcceptLanguage { get; set; } = "zh-cn";
    public bool DownloadAuthorAvatars { get; set; }
    public bool SyncTags { get; set; }

    public long ActiveIllustrations { get; set; }
    public long SyncedCount { get; set; }
    public long PendingOrUnsyncedCount { get; set; }
    public long DeletedOnSourceCount { get; set; }
    public long NotMatchedCount { get; set; }
    public long FailedCount { get; set; }
}

public sealed class RunPixivSyncJobRequest
{
    public List<Guid>? IllustrationIds { get; set; }
    public int? MaxItems { get; set; }
    public bool ForceResync { get; set; }
    public bool RetryFailed { get; set; } = true;
    public bool IncludeDeletedOnSource { get; set; }
    public bool IncludeNotMatched { get; set; }
    public bool? DownloadAuthorAvatars { get; set; }
    public Guid? InitializationRunId { get; set; }
}

public sealed class PixivSyncItemError
{
    public Guid IllustrationId { get; set; }
    public string ItemKey { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
}

public sealed class PixivSyncJobResultDto
{
    public int TotalCandidateIllustrations { get; set; }
    public int UniquePidsRequested { get; set; }
    public int ProcessedIllustrations { get; set; }
    public int SyncedIllustrations { get; set; }
    public int DeletedOnSourceIllustrations { get; set; }
    public int NotMatchedIllustrations { get; set; }
    public int SkippedIllustrations { get; set; }
    public int FailedIllustrations { get; set; }
    public int AuthorsCreated { get; set; }
    public int AuthorsLinked { get; set; }
    public int AvatarsDownloaded { get; set; }
    public int NewTagsCreated { get; set; }
    public int TagLinksAdded { get; set; }
    public string? StoppedEarlyReason { get; set; }
    public List<PixivSyncItemError> Errors { get; set; } = new();
}

public sealed class PixivOAuthStartResponseDto
{
    public string LoginUrl { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
}

public sealed class PixivOAuthExchangeRequest
{
    public string State { get; set; } = string.Empty;
    public string CodeOrCallbackUrl { get; set; } = string.Empty;
}

public sealed class PixivSaveTokenRequest
{
    public string RefreshToken { get; set; } = string.Empty;
}

public sealed class PixivAuthResultDto
{
    public bool Success { get; set; }
    public string? RefreshToken { get; set; }
    public string? UserId { get; set; }
    public string? UserName { get; set; }
    public bool PersistedToStore { get; set; }
    public string? Message { get; set; }
}

public sealed class BindPixivRequest
{
    public string PidOrUrl { get; set; } = string.Empty;
    public int? PageIndex { get; set; }
    public bool SyncNow { get; set; } = true;
}

public sealed class BindPixivResultDto
{
    public IllustrationDetailDto Illustration { get; set; } = null!;
    public bool Synced { get; set; }
    public string SyncStatus { get; set; } = "pending";
    public string? Message { get; set; }
}
