namespace IllustrationManagerBackend.Configuration;

public class StorageRoot
{
    public string Name { get; set; } = string.Empty; // 标识，比如 local1 / nas1
    public string RootDirectory { get; set; } = string.Empty; // 物理目录
    public string? ThumbnailsDirectory { get; set; } // 可单独为该根配置缩略图目录
}

public class StorageRootOptions
{
    public const string SectionName = "StorageRoots";

    // 支持多个根，每个根有自己的目录和缩略图目录
    public List<StorageRoot> Roots { get; set; } = new();
}

