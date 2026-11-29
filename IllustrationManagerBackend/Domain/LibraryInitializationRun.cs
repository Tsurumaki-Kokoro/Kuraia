using System;
using System.Collections.Generic;

namespace IllustrationManagerBackend.Domain;

/// <summary>
/// Represents a coordinated, resumable full-library initialization run
/// (optional full import, pre-check checklist, and dual-track ONNX + Pixiv enrichment).
/// </summary>
public class LibraryInitializationRun
{
    public Guid Id { get; set; }

    /// <summary>
    /// importing | preparing | running | paused | completed | cancelled
    /// </summary>
    public string Status { get; set; } = "preparing";

    /// <summary>
    /// IANA or Windows timezone identifier used for time window and daily quota reset.
    /// </summary>
    public string TimeZoneId { get; set; } = "UTC";

    /// <summary>
    /// Optional JSON array of target storage root names; null or empty means all online roots.
    /// </summary>
    public string? TargetRootsJson { get; set; }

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

    public Guid? ImportJobId { get; set; }
    public bool ImportCompleted { get; set; }
    public bool PrecheckCompleted { get; set; }

    public Guid? ActiveAutoTagJobId { get; set; }
    public DateTimeOffset? AutoTagLastRunAt { get; set; }
    public string? AutoTagPausedReason { get; set; }

    public Guid? ActivePixivJobId { get; set; }
    public DateTimeOffset? PixivLastRunAt { get; set; }
    public DateTimeOffset? PixivCooldownUntil { get; set; }
    public string? PixivPausedReason { get; set; }

    public string? PixivQuotaDate { get; set; }
    public int PixivQuotaUsedToday { get; set; }

    public int AutoTagTotal { get; set; }
    public int AutoTagFilteredOutCount { get; set; }
    public int PixivTotal { get; set; }
    public int PixivFilteredOutCount { get; set; }

    public string? PauseReason { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public ICollection<LibraryInitializationItem> Items { get; set; } = new List<LibraryInitializationItem>();
}
