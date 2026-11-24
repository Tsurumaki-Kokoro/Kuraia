using System;

namespace IllustrationManagerBackend.Domain;

public class BackgroundJob
{
    public Guid Id { get; set; }
    public string JobType { get; set; } = null!;
    public string Status { get; set; } = "queued";
    public string? PayloadJson { get; set; }

    public int TotalItems { get; set; }
    public int ProcessedItems { get; set; }
    public int SucceededItems { get; set; }
    public int FailedItems { get; set; }
    public int SkippedItems { get; set; }
    public string? CurrentItemLabel { get; set; }

    public string? ResultSummaryJson { get; set; }
    public string? ErrorMessage { get; set; }
    public string? ErrorSamplesJson { get; set; }

    public DateTimeOffset QueuedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
