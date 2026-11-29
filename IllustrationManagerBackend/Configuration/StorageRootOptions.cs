namespace IllustrationManagerBackend.Configuration;

public class StorageRoot
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string RootDirectory { get; set; } = string.Empty;
    public bool ReadOnly { get; set; }
    public string? SentinelFile { get; set; }
    public bool AutoTagOnImport { get; set; }
    public bool AutoPixivSyncOnImport { get; set; }
}
