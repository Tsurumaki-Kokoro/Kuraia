namespace IllustrationManagerBackend.Application.Jobs;

public static class BackgroundJobTypes
{
    public const string Import = "import";
    public const string MissingScan = "missing-scan";
    public const string DuplicateScan = "duplicate-scan";
    public const string PixaiTag = "pixai-tag";
    public const string PixivSync = "pixiv-sync";

    public static bool IsValid(string? jobType)
    {
        return jobType is Import or MissingScan or DuplicateScan or PixaiTag or PixivSync;
    }
}

public static class BackgroundJobStatuses
{
    public const string Queued = "queued";
    public const string Running = "running";
    public const string Completed = "completed";
    public const string CompletedWithErrors = "completed_with_errors";
    public const string Failed = "failed";
    public const string Cancelled = "cancelled";

    public static bool IsActive(string? status)
    {
        return status is Queued or Running;
    }
}

public sealed class BackgroundJobErrorSample
{
    public string ItemKey { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
}

public sealed class BackgroundJobDto
{
    public Guid Id { get; set; }
    public string JobType { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? PayloadJson { get; set; }

    public int TotalItems { get; set; }
    public int ProcessedItems { get; set; }
    public int SucceededItems { get; set; }
    public int FailedItems { get; set; }
    public int SkippedItems { get; set; }
    public string? CurrentItemLabel { get; set; }

    public string? ResultSummaryJson { get; set; }
    public string? ErrorMessage { get; set; }
    public List<BackgroundJobErrorSample> ErrorSamples { get; set; } = new();

    public DateTimeOffset QueuedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class BackgroundJobQueryParameters
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string? JobType { get; set; }
    public string? Status { get; set; }
}
