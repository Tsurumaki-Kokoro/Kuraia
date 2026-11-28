namespace IllustrationManagerBackend.Configuration;

public class StorageRoot
{
    public string Name { get; set; } = string.Empty; // 标识，比如 local1 / nas1
    public string RootDirectory { get; set; } = string.Empty; // 物理目录
    public string? ThumbnailsDirectory { get; set; } // 可单独为该根配置缩略图目录
    public bool ReadOnly { get; set; } // 容器 :ro 只读挂载时禁用物理删除
    public string? SentinelFile { get; set; } // 可选哨兵文件（如 .im-root），防止空挂载误标全库缺失
    public bool AutoTagOnImport { get; set; } // 导入发现新图后自动入队 PixAI ONNX 打标
    public bool AutoPixivSyncOnImport { get; set; } // 导入发现新图后自动入队 Pixiv 元数据同步
}

public class StorageRootOptions
{
    public const string SectionName = "StorageRoots";

    // 支持多个根，每个根有自己的目录和缩略图目录
    public List<StorageRoot> Roots { get; set; } = new();
}

