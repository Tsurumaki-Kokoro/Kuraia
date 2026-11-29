using System;

namespace IllustrationManagerBackend.Domain;

/// <summary>
/// Materialized checksum duplicate group summary to avoid expensive live GROUP BY queries.
/// </summary>
public class DuplicateGroupSnapshot
{
    public string Checksum { get; set; } = string.Empty;
    public int FileCount { get; set; }
    public long TotalSizeBytes { get; set; }
    public long ReclaimableBytes { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
