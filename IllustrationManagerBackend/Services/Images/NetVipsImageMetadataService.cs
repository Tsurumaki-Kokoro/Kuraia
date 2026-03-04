using IllustrationManagerBackend.Services.FileSystem;
using IllustrationManagerBackend.Services.Paths;
using NetVips;

namespace IllustrationManagerBackend.Services.Images;

/// <summary>
/// 基于 NetVips 的图像元数据提取和缩略图生成服务。
/// 只从原始目录读取，所有生成文件写入 GeneratedDataRoot 下。
/// </summary>
public class NetVipsImageMetadataService : IImageMetadataService
{
    private readonly IThumbnailPathService _thumbnailPathService;

    public NetVipsImageMetadataService(IThumbnailPathService thumbnailPathService)
    {
        _thumbnailPathService = thumbnailPathService;
    }

    public async Task<(ImageMetadata metadata, string thumbnailRelativePath)> ProcessImageAsync(
        FileInfoModel fileInfo,
        CancellationToken cancellationToken = default)
    {
        // 原图绝对路径（只读访问）
        var sourcePath = Path.Combine(fileInfo.RootDirectory,
            fileInfo.RelativePath.Replace('/', Path.DirectorySeparatorChar));

        if (!File.Exists(sourcePath))
        {
            throw new FileNotFoundException($"Source image not found: {sourcePath}");
        }

        using var image = Image.NewFromFile(sourcePath, access: Enums.Access.Sequential);

        var width = image.Width;
        var height = image.Height;
        var colorSpace = image.Interpretation.ToString();
        var format = image.Format.ToString();

        // 生成缩略图路径（相对 + 物理），在 GeneratedDataRoot 下
        var thumbRelative = _thumbnailPathService.GetThumbnailRelativePath(
            fileInfo.RootName,
            fileInfo.RelativePath,
            extensionOverride: "jpg");

        var thumbPhysical = _thumbnailPathService.GetPhysicalPath(thumbRelative);

        // 确保目录存在
        var thumbDir = Path.GetDirectoryName(thumbPhysical);
        if (!string.IsNullOrEmpty(thumbDir) && !Directory.Exists(thumbDir))
        {
            Directory.CreateDirectory(thumbDir);
        }

        // 生成缩略图：最长边固定，比如 512，保持比例
        const int maxSize = 512;
        var scale = Math.Min((double)maxSize / width, (double)maxSize / height);
        if (scale > 1.0)
        {
            scale = 1.0; // 不放大，只缩小
        }

        // 使用 NetVips resize
        using var thumb = image.Resize(scale);

        // 写入 JPEG（只写入 GeneratedDataRoot 下的路径）
        thumb.WriteToFile(thumbPhysical);

        var metadata = new ImageMetadata(
            width,
            height,
            colorSpace,
            format);

        // 模拟异步
        await Task.CompletedTask;

        return (metadata, thumbRelative);
    }
}
