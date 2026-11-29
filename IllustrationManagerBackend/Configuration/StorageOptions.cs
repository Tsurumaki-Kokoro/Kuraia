namespace IllustrationManagerBackend.Configuration;

public class StorageOptions
{
    public const string SectionName = "Storage";

    // 容器内统一映射的总媒体根目录（Unraid/Docker 模式下供 Web UI 浏览建库）
    public string? MediaRoot { get; set; }

    // 持久化应用数据根目录（存放 secrets、dictionaries、avatars 及默认 thumbnails）
    public string DataRoot { get; set; } = string.Empty;

    // 可选：独立缩略图根目录；留空时默认落盘在 {DataRoot}/thumbnails
    public string? ThumbnailRoot { get; set; }

    public string? ResolveDataRoot()
    {
        return string.IsNullOrWhiteSpace(DataRoot) ? null : DataRoot.Trim();
    }

    public string? ResolveThumbnailRoot()
    {
        if (!string.IsNullOrWhiteSpace(ThumbnailRoot))
        {
            return ThumbnailRoot.Trim();
        }

        var dataRoot = ResolveDataRoot();
        return string.IsNullOrWhiteSpace(dataRoot)
            ? null
            : Path.Combine(dataRoot, "thumbnails");
    }
}
