using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using IllustrationManagerBackend.Configuration;
using IllustrationManagerBackend.Infrastructure.Persistence;
using IllustrationManagerBackend.Services.Paths;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace IllustrationManagerBackend.Controllers;

[ApiController]
[Route("api/images")]
public class ImagesController : ControllerBase
{
    private readonly AppDbContext _dbContext;
    private readonly IThumbnailPathService _thumbnailPathService;
    private readonly StorageOptions _storageOptions;
    private readonly StorageRootOptions _storageRootOptions;

    public ImagesController(
        AppDbContext dbContext,
        IThumbnailPathService thumbnailPathService,
        IOptions<StorageOptions> storageOptions,
        IOptions<StorageRootOptions> storageRootOptions)
    {
        _dbContext = dbContext;
        _thumbnailPathService = thumbnailPathService;
        _storageOptions = storageOptions.Value;
        _storageRootOptions = storageRootOptions.Value;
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
                f.FilePath,
                f.FileExtension,
                Source = f.Illustration.Source
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (file == null)
        {
            return NotFound();
        }

        var rootDirectory = ResolveRootDirectory(file.Source);
        if (string.IsNullOrWhiteSpace(rootDirectory))
        {
            return Problem("Storage root is not configured for this image.");
        }

        var physicalPath = Path.Combine(
            rootDirectory,
            file.FilePath.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar));

        if (!System.IO.File.Exists(physicalPath))
        {
            return NotFound();
        }

        var contentType = GetContentTypeFromExtension(file.FileExtension) ?? "image/jpeg";
        return PhysicalFile(physicalPath, contentType);
    }

    /// <summary>
    /// 获取插图文件的缩略图，返回 image/jpeg。
    /// </summary>
    [HttpGet("{fileId:guid}/thumbnail")]
    public async Task<IActionResult> GetThumbnail(Guid fileId, CancellationToken cancellationToken)
    {
        var file = await _dbContext.IllustrationFiles
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == fileId, cancellationToken);

        if (file == null)
        {
            return NotFound();
        }

        if (string.IsNullOrWhiteSpace(file.ThumbnailPath))
        {
            return NotFound("Thumbnail not available for this file.");
        }

        string physicalPath;

        // ThumbnailPath 当前设计为相对于 ThumbnailRoot 的路径，直接用 ThumbnailPathService 解析
        try
        {
            physicalPath = _thumbnailPathService.GetPhysicalPath(file.ThumbnailPath);
        }
        catch (Exception ex)
        {
            return Problem(ex.Message);
        }

        if (!System.IO.File.Exists(physicalPath))
        {
            return NotFound();
        }

        // 缩略图统一按 jpeg 输出
        const string contentType = "image/jpeg";
        return PhysicalFile(physicalPath, contentType);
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
            _ => null
        };
    }

    private string? ResolveRootDirectory(string? rootName)
    {
        if (!string.IsNullOrWhiteSpace(rootName))
        {
            var configuredRoot = _storageRootOptions.Roots.FirstOrDefault(r => r.Name == rootName);
            if (configuredRoot != null)
            {
                return configuredRoot.RootDirectory;
            }
        }

        return _storageRootOptions.Roots.Count == 0 || string.IsNullOrWhiteSpace(rootName)
            ? _storageOptions.RootDirectory
            : null;
    }
}
