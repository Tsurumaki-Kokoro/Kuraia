using System.Security.Cryptography;
using System.Text;
using IllustrationManagerBackend.Configuration;
using Microsoft.Extensions.Options;

namespace IllustrationManagerBackend.Services.Paths;

/// <summary>
/// 统一负责缩略图相对路径和物理路径的生成，确保所有缩略图都写入 GeneratedDataRoot 下，
/// 不会写回原始图片目录。
/// </summary>
public interface IThumbnailPathService
{
    /// <summary>
    /// 根据根名称和原始文件的相对路径，生成缩略图的相对路径（相对于 GeneratedDataRoot）。
    /// 例如：rootName = "local-default", relativeFilePath = "sub/dir/image.jpg"
    /// 返回："thumbnails/local-default/ab/0123abcd....ef.jpg"。
    /// 其中 "ab" 为根据相对路径计算出的哈希分区目录，文件名也使用完整哈希，
    /// 这样内部目录结构与文件名都不暴露原始路径，仅依赖哈希。
    /// </summary>
    string GetThumbnailRelativePath(string rootName, string relativeFilePath, string? extensionOverride = null);

    /// <summary>
    /// 将相对路径转换为绝对磁盘路径（基于 StorageOptions.GeneratedDataRoot）。
    /// </summary>
    string GetPhysicalPath(string thumbnailRelativePath);
}

public class ThumbnailPathService : IThumbnailPathService
{
    private readonly StorageOptions _options;

    public ThumbnailPathService(IOptions<StorageOptions> options)
    {
        _options = options.Value;
    }

    public string GetThumbnailRelativePath(string rootName, string relativeFilePath, string? extensionOverride = null)
    {
        if (string.IsNullOrWhiteSpace(rootName))
            throw new ArgumentException("Root name is required", nameof(rootName));
        if (string.IsNullOrWhiteSpace(relativeFilePath))
            throw new ArgumentException("Relative file path is required", nameof(relativeFilePath));

        // 统一使用正斜杠表示路径片段
        var normalized = relativeFilePath
            .Replace('\\', '/')
            .TrimStart('/');

        // 扩展名：允许调用方覆盖，否则从原路径推断，默认为 jpg
        var ext = extensionOverride;
        if (string.IsNullOrWhiteSpace(ext))
        {
            var dotIndex = normalized.LastIndexOf('.');
            ext = dotIndex >= 0 ? normalized[(dotIndex + 1)..] : "jpg";
        }

        // 基于规范化相对路径计算完整哈希（UTF8 + SHA256）
        var fullHash = ComputeFullHash(normalized);

        // 分区目录：当前仅使用哈希前 1 个字节（2 位十六进制），例如 "0e"
        var partition = ComputePartitionSegment(fullHash);

        // 目录结构：thumbnails/{rootName}/{partition}/{fullHash}.{ext}
        var thumbRelative = $"thumbnails/{rootName}/{partition}/{fullHash}.{ext}";
        return thumbRelative;
    }

    public string GetPhysicalPath(string thumbnailRelativePath)
    {
        if (string.IsNullOrWhiteSpace(_options.ThumbnailRoot))
        {
            throw new InvalidOperationException("StorageOptions.ThumbnailRoot is not configured.");
        }

        if (string.IsNullOrWhiteSpace(thumbnailRelativePath))
        {
            throw new ArgumentException("Thumbnail relative path is required", nameof(thumbnailRelativePath));
        }

        var combined = Path.Combine(_options.ThumbnailRoot, thumbnailRelativePath
            .Replace('\\', Path.DirectorySeparatorChar)
            .Replace('/', Path.DirectorySeparatorChar));

        return combined;
    }

    /// <summary>
    /// 计算完整的 SHA256 哈希（小写十六进制字符串）。
    /// </summary>
    private static string ComputeFullHash(string normalizedRelativePath)
    {
        using var sha = SHA256.Create();
        var bytes = Encoding.UTF8.GetBytes(normalizedRelativePath);
        var hash = sha.ComputeHash(bytes);
        // 转成连续小写 hex，例如 "0123abcd..."
        var sb = new StringBuilder(hash.Length * 2);
        foreach (var b in hash)
        {
            sb.Append(b.ToString("x2"));
        }
        return sb.ToString();
    }

    /// <summary>
    /// 根据完整哈希获取分区目录名。
    /// 当前实现：取哈希前 2 个字符，例如 "0e"。
    /// 如果未来需要多级目录，可以在这里扩展（例如使用前 4 个字符，组成 "0e/7a"）。
    /// </summary>
    private static string ComputePartitionSegment(string fullHash)
    {
        if (string.IsNullOrEmpty(fullHash) || fullHash.Length < 2)
        {
            return "00";
        }

        return fullHash[..2];
    }
}
