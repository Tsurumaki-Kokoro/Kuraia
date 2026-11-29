using System;

namespace IllustrationManagerBackend.Domain;

/// <summary>
/// Web UI dynamically created library root stored in PostgreSQL (Unraid-style single MediaRoot model).
/// </summary>
public class ManagedStorageRoot
{
    public Guid Id { get; set; }

    /// <summary>
    /// Immutable lowercase path-safe key used in Illustration.Source, IllustrationFile.RootName, and thumbnail paths.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Editable human-friendly library name (supports Chinese/Unicode).
    /// </summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>
    /// Resolved absolute directory path inside the container (validated under Storage:MediaRoot).
    /// </summary>
    public string RootDirectory { get; set; } = string.Empty;

    public bool ReadOnly { get; set; }
    public string? SentinelFile { get; set; }
    public bool AutoTagOnImport { get; set; }
    public bool AutoPixivSyncOnImport { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
