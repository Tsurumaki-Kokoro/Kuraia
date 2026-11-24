using System;

namespace IllustrationManagerBackend.Domain;

public class IllustrationInferenceLog
{
    public Guid Id { get; set; }
    public Guid IllustrationId { get; set; }
    public Illustration Illustration { get; set; } = null!;

    public string Provider { get; set; } = null!;
    public string ModelVersion { get; set; } = null!;
    public string Status { get; set; } = "succeeded";
    public DateTimeOffset ProcessedAt { get; set; } = DateTimeOffset.UtcNow;
    public string? ErrorMessage { get; set; }
}
