using System;

namespace IllustrationManagerBackend.Domain;

public class IllustrationExternalSource
{
    public Guid Id { get; set; }
    public Guid IllustrationId { get; set; }
    public Illustration Illustration { get; set; } = null!;

    public string Platform { get; set; } = null!;
    public string ExternalId { get; set; } = null!;
    public int? PageIndex { get; set; }
    public string? SourceUrl { get; set; }
    public string? OriginalTitle { get; set; }
    public string? OriginalCaption { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public int? XRestrict { get; set; }
    public string SyncStatus { get; set; } = "pending";
    public DateTimeOffset? SyncedAt { get; set; }
    public string? LastError { get; set; }
    public string? RawMetadataJson { get; set; }
}
