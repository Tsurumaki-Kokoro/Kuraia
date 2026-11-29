using Kuraia.Backend.Services.FileSystem;

namespace Kuraia.Backend.Services.Images;

public record ImageMetadata(
    int Width,
    int Height,
    string? ColorSpace,
    string? Format
);

public interface IImageMetadataService
{
    Task<(ImageMetadata metadata, string thumbnailRelativePath)> ProcessImageAsync(
        FileInfoModel fileInfo,
        CancellationToken cancellationToken = default);
}

