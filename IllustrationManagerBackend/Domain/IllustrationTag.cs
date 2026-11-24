using System;

namespace IllustrationManagerBackend.Domain;

public class IllustrationTag
{
    public Guid IllustrationId { get; set; }
    public Illustration Illustration { get; set; } = null!;

    public Guid TagId { get; set; }
    public Tag Tag { get; set; } = null!;

    public string Source { get; set; } = "manual";
    public string? Provider { get; set; }
    public string? ModelVersion { get; set; }
    public float? Confidence { get; set; }
    public bool IsRejected { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

