namespace IllustrationManagerBackend.Application.Initialization;

public static class InitializationRunStatuses
{
    public const string Importing = "importing";
    public const string Preparing = "preparing";
    public const string Running = "running";
    public const string Paused = "paused";
    public const string Completed = "completed";
    public const string Cancelled = "cancelled";

    public static readonly List<string> Active = [Importing, Preparing, Running];
    public static readonly List<string> ActiveOrPaused = [Importing, Preparing, Running, Paused];

    public static bool IsActiveOrPaused(string? status) =>
        status is Importing or Preparing or Running or Paused;
}

public static class InitializationTracks
{
    public const string Onnx = "onnx";
    public const string Pixiv = "pixiv";
}

public static class InitializationItemStatuses
{
    public const string Pending = "pending";
    public const string Succeeded = "succeeded";
    public const string Failed = "failed";
    public const string Skipped = "skipped";
}

public class StartInitializationRunRequest
{
    public string? TimeZoneId { get; set; }
    public List<string>? TargetRoots { get; set; }
    public bool RunImport { get; set; } = true;

    public bool EnableAutoTag { get; set; } = true;
    public int AutoTagBatchSize { get; set; } = 100;
    public int AutoTagIntervalMinutes { get; set; } = 10;
    public int? AutoTagWindowStartHour { get; set; }
    public int? AutoTagWindowEndHour { get; set; }

    public bool EnablePixivSync { get; set; } = true;
    public int PixivBatchSize { get; set; } = 25;
    public int PixivIntervalMinutes { get; set; } = 15;
    public int PixivDailyQuota { get; set; } = 800;
    public int PixivCooldownHours { get; set; } = 6;
    public bool PixivDownloadAuthorAvatars { get; set; } = true;

    public bool EnableDailyAutomationOnComplete { get; set; } = true;
}

public class InitializationItemQueryParameters
{
    public string? Track { get; set; }
    public string? Status { get; set; } = InitializationItemStatuses.Failed;
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}

public class RetryInitializationFailedRequest
{
    public string Track { get; set; } = "all";
}

public class InitializationTrackProgressDto
{
    public bool Enabled { get; set; }
    public int Total { get; set; }
    public int FilteredOut { get; set; }
    public int Pending { get; set; }
    public int Succeeded { get; set; }
    public int Failed { get; set; }
    public int Skipped { get; set; }
    public Guid? ActiveJobId { get; set; }
    public DateTimeOffset? LastRunAt { get; set; }
    public DateTimeOffset? NextRunAt { get; set; }
    public string? PausedReason { get; set; }
}

public class InitializationRunDto
{
    public Guid Id { get; set; }
    public string Status { get; set; } = string.Empty;
    public string TimeZoneId { get; set; } = "UTC";
    public List<string>? TargetRoots { get; set; }

    public bool RunImport { get; set; }
    public Guid? ImportJobId { get; set; }
    public string? ImportJobStatus { get; set; }
    public bool ImportCompleted { get; set; }
    public bool PrecheckCompleted { get; set; }

    public bool EnableAutoTag { get; set; }
    public int AutoTagBatchSize { get; set; }
    public int AutoTagIntervalMinutes { get; set; }
    public int? AutoTagWindowStartHour { get; set; }
    public int? AutoTagWindowEndHour { get; set; }
    public bool IsInAutoTagWindow { get; set; }

    public bool EnablePixivSync { get; set; }
    public int PixivBatchSize { get; set; }
    public int PixivIntervalMinutes { get; set; }
    public int PixivDailyQuota { get; set; }
    public int PixivCooldownHours { get; set; }
    public bool PixivDownloadAuthorAvatars { get; set; }
    public string? PixivQuotaDate { get; set; }
    public int PixivQuotaUsedToday { get; set; }
    public DateTimeOffset? PixivCooldownUntil { get; set; }

    public bool EnableDailyAutomationOnComplete { get; set; }
    public string? PauseReason { get; set; }

    public InitializationTrackProgressDto AutoTag { get; set; } = new();
    public InitializationTrackProgressDto Pixiv { get; set; } = new();

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public class InitializationItemDto
{
    public Guid Id { get; set; }
    public Guid IllustrationId { get; set; }
    public string Track { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? ExternalId { get; set; }
    public int? PageIndex { get; set; }
    public string? FileLabel { get; set; }
    public string? ErrorMessage { get; set; }
    public int AttemptCount { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
}

public class InitializationOverviewDto
{
    public InitializationRunDto? ActiveRun { get; set; }
    public InitializationRunDto? LatestRun { get; set; }
    public bool HasActiveRun { get; set; }
    public bool BlocksManualImport { get; set; }
    public bool BlocksMissingScan { get; set; }
    public string? GateMessage { get; set; }
}
