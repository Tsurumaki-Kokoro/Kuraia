using System;
using System.Threading;
using System.Threading.Tasks;
using Kuraia.Backend.Infrastructure.Persistence;
using Kuraia.Backend.Services.Paths;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;

namespace Kuraia.Backend.Controllers;

[ApiController]
[Route("api/images")]
public class ImagesController : ControllerBase
{
    private readonly AppDbContext _dbContext;
    private readonly IThumbnailPathService _thumbnailPathService;
    private readonly IStoragePathResolver _storagePathResolver;

    public ImagesController(
        AppDbContext dbContext,
        IThumbnailPathService thumbnailPathService,
        IStoragePathResolver storagePathResolver)
    {
        _dbContext = dbContext;
        _thumbnailPathService = thumbnailPathService;
        _storagePathResolver = storagePathResolver;
    }

    /// <summary>
    /// 获取插图文件的原始图像，返回 image/jpeg（或对应扩展名）。
    /// </summary>
    [HttpGet("{fileId:guid}/full")]
    public async Task<IActionResult> GetFullImage(Guid fileId, CancellationToken cancellationToken)
    {
        var file = await _dbContext.IllustrationFiles
            .AsNoTracking()
            .Where(f => f.Id == fileId)
            .Select(f => new
            {
                f.RootName,
                f.FilePath,
                f.FileExtension,
                Source = f.Illustration.Source
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (file == null)
        {
            return NotFound();
        }

        var rootName = !string.IsNullOrWhiteSpace(file.RootName) ? file.RootName : file.Source;
        var rootDirectory = _storagePathResolver.ResolveRootDirectory(rootName);
        if (string.IsNullOrWhiteSpace(rootDirectory))
        {
            return Problem("Storage root is not configured for this image.");
        }

        var physicalPath = _storagePathResolver.ResolvePhysicalFilePath(
            file.FilePath,
            rootName,
            fallbackToOtherRoots: false);

        if (string.IsNullOrWhiteSpace(physicalPath) || !System.IO.File.Exists(physicalPath))
        {
            return NotFound();
        }

        var contentType = GetContentTypeFromExtension(file.FileExtension) ?? "image/jpeg";
        var fileInfo = new System.IO.FileInfo(physicalPath);
        var etag = new EntityTagHeaderValue($"\"{fileInfo.Length:x}-{fileInfo.LastWriteTimeUtc.Ticks:x}\"");
        Response.Headers.CacheControl = "private, max-age=86400";
        return PhysicalFile(
            physicalPath,
            contentType,
            lastModified: new DateTimeOffset(fileInfo.LastWriteTimeUtc),
            entityTag: etag,
            enableRangeProcessing: true);
    }

    /// <summary>
    /// 获取插图文件的缩略图（支持 WebP 与历史 JPEG）。
    /// </summary>
    [HttpGet("{fileId:guid}/thumbnail")]
    public async Task<IActionResult> GetThumbnail(Guid fileId, CancellationToken cancellationToken)
    {
        var thumbnailPath = await _dbContext.IllustrationFiles
            .AsNoTracking()
            .Where(f => f.Id == fileId)
            .Select(f => f.ThumbnailPath)
            .FirstOrDefaultAsync(cancellationToken);

        if (thumbnailPath == null)
        {
            // Distinguish between file not found vs missing thumbnail path is not needed for 404,
            // or check existence if needed; returning NotFound covers both cleanly.
            return NotFound();
        }

        if (string.IsNullOrWhiteSpace(thumbnailPath))
        {
            return NotFound("Thumbnail not available for this file.");
        }

        string physicalPath;

        // ThumbnailPath 当前设计为相对于 ThumbnailRoot 的路径，直接用 ThumbnailPathService 解析
        try
        {
            physicalPath = _thumbnailPathService.GetPhysicalPath(thumbnailPath);
        }
        catch (Exception ex)
        {
            return Problem(ex.Message);
        }

        if (!System.IO.File.Exists(physicalPath))
        {
            return NotFound();
        }

        var contentType = GetContentTypeFromExtension(Path.GetExtension(physicalPath)) ?? "image/jpeg";
        var fileInfo = new System.IO.FileInfo(physicalPath);
        var etag = new EntityTagHeaderValue($"\"{fileInfo.Length:x}-{fileInfo.LastWriteTimeUtc.Ticks:x}\"");
        Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        return PhysicalFile(
            physicalPath,
            contentType,
            lastModified: new DateTimeOffset(fileInfo.LastWriteTimeUtc),
            entityTag: etag,
            enableRangeProcessing: false);
    }

    private static string? GetContentTypeFromExtension(string extension)
    {
        if (string.IsNullOrWhiteSpace(extension))
        {
            return null;
        }

        var ext = extension.Trim().TrimStart('.').ToLowerInvariant();
        return ext switch
        {
            "jpg" => "image/jpeg",
            "jpeg" => "image/jpeg",
            "png" => "image/png",
            "gif" => "image/gif",
            "webp" => "image/webp",
            "bmp" => "image/bmp",
            "avif" => "image/avif",
            "heic" => "image/heic",
            "heif" => "image/heif",
            _ => null
        };
    }
}
