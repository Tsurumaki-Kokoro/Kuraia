namespace IllustrationManagerBackend.Configuration;

public class StorageOptions
{
    public const string SectionName = "Storage";

    // 原始插图数据根目录（只读）
    public string RootDirectory { get; set; } = string.Empty;

    // 缩略图根目录（所有缩略图文件写在此目录或其子目录下）
    public string ThumbnailRoot { get; set; } = string.Empty;

    // 预留：多根时的默认根名称，如未指定则使用第一个 StorageRoots 中的配置
    public string? DefaultRootName { get; set; }
}
