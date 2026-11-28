using System;

namespace IllustrationManagerBackend.Domain;

/// <summary>
/// Pre-checked work item for an initialization track (onnx or pixiv) with per-item reconciliation.
/// </summary>
public class LibraryInitializationItem
{
    public Guid Id { get; set; }

    public Guid RunId { get; set; }
    public LibraryInitializationRun Run { get; set; } = null!;

    public Guid IllustrationId { get; set; }
    public Illustration Illustration { get; set; } = null!;

    /// <summary>
    /// onnx | pixiv
    /// </summary>
    public string Track { get; set; } = null!;

    /// <summary>
    /// pending | succeeded | failed | skipped
    /// </summary>
    public string Status { get; set; } = "pending";

    public string? ExternalId { get; set; }
    public int? PageIndex { get; set; }
    public string? FileLabel { get; set; }
    public string? ErrorMessage { get; set; }
    public int AttemptCount { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
}
