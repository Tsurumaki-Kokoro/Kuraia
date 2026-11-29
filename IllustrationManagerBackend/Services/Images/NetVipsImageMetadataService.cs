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

    // 最大缩略图边长与 JPEG 质量可以后续抽到配置，这里先用常量集中管理
    private const int MaxThumbnailSize = 512;
    private const int JpegQuality = 80;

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

        cancellationToken.ThrowIfCancellationRequested();

        // 先读取原图以获取精确的元数据（宽高、色彩空间、格式）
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

        cancellationToken.ThrowIfCancellationRequested();

        // 如果缩略图已存在且大小大于 0，则认为有效，直接跳过重建
        var thumbFileInfo = new FileInfo(thumbPhysical);
        if (thumbFileInfo.Exists && thumbFileInfo.Length > 0)
        {
            var metadata = new ImageMetadata(width, height, colorSpace, format);
            await Task.CompletedTask;
            return (metadata, thumbRelative);
        }

        // 使用 NetVips Thumbnail 在解码阶段做降采样，避免先完整解码再缩放
        // 这里使用最长边 MaxThumbnailSize，并保持纵横比
        using var thumb = Image.Thumbnail(sourcePath, MaxThumbnailSize, size: Enums.Size.Down);

        cancellationToken.ThrowIfCancellationRequested();

        // 写入 JPEG（只写入 DataRoot/ThumbnailRoot 下的路径），保留 ICC 色彩配置并剥离大体积 XMP/EXIF
        thumb.WriteToFile(thumbPhysical, new VOption
        {
            { "Q", JpegQuality },
            { "keep", Enums.ForeignKeep.Icc }
        });

        var resultMetadata = new ImageMetadata(
            width,
            height,
            colorSpace,
            format);

        // 模拟异步
        await Task.CompletedTask;

        return (resultMetadata, thumbRelative);
    }
}
