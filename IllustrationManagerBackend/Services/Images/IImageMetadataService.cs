using IllustrationManagerBackend.Services.FileSystem;

namespace IllustrationManagerBackend.Services.Images;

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

