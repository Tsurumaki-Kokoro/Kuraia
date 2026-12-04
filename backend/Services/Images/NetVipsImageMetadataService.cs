using Kuraia.Backend.Services.FileSystem;
using Kuraia.Backend.Services.Paths;
using NetVips;

namespace Kuraia.Backend.Services.Images;

/// <summary>
/// 基于 NetVips 的图像元数据提取和缩略图生成服务。
/// 只从原始目录读取，所有生成文件写入 GeneratedDataRoot 下。
/// </summary>
public class NetVipsImageMetadataService : IImageMetadataService
{
    private readonly IThumbnailPathService _thumbnailPathService;

    // 最大缩略图边长与 WebP 质量可以后续抽到配置，这里先用常量集中管理
    private const int MaxThumbnailSize = 440;
    private const int WebpQuality = 78;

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
        using var image = ResilientVipsLoader.LoadImage(sourcePath, Enums.Access.Sequential);

        var width = image.Width;
        var height = image.Height;
        var colorSpace = image.Interpretation.ToString();
        var format = image.Format.ToString();

        // 生成缩略图路径（相对 + 物理），在 GeneratedDataRoot 下
        var thumbRelative = _thumbnailPathService.GetThumbnailRelativePath(
            fileInfo.RootName,
            fileInfo.RelativePath,
            extensionOverride: "webp");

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

        // 使用 ResilientVipsLoader 生成 WebP 缩略图（支持 FailOn.None、Buffer/偏移回退与 BMP 解码）
        var webpBytes = ResilientVipsLoader.EncodeThumbnailBuffer(
            sourcePath,
            MaxThumbnailSize,
            ".webp",
            new VOption
            {
                { "Q", WebpQuality },
                { "keep", Enums.ForeignKeep.Icc }
            });

        cancellationToken.ThrowIfCancellationRequested();

        // 先编码完成再原子写盘，避免解码失败留下 0 字节损坏缩略图
        await File.WriteAllBytesAsync(thumbPhysical, webpBytes, cancellationToken);

        var resultMetadata = new ImageMetadata(
            width,
            height,
            colorSpace,
            format);

        return (resultMetadata, thumbRelative);
    }
}
