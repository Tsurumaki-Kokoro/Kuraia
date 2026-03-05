using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using IllustrationManagerBackend.Configuration;
using IllustrationManagerBackend.Domain;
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

    public ImagesController(
        AppDbContext dbContext,
        IThumbnailPathService thumbnailPathService,
        IOptions<StorageOptions> storageOptions)
    {
        _dbContext = dbContext;
        _thumbnailPathService = thumbnailPathService;
        _storageOptions = storageOptions.Value;
    }

    /// <summary>
    /// 获取插图文件的原始图像，返回 image/jpeg（或对应扩展名）。
    /// </summary>
    [HttpGet("{fileId:guid}/full")]
    public async Task<IActionResult> GetFullImage(Guid fileId, CancellationToken cancellationToken)
    {
        var file = await _dbContext.IllustrationFiles
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == fileId, cancellationToken);

        if (file == null)
        {
            return NotFound();
        }

        if (string.IsNullOrWhiteSpace(_storageOptions.RootDirectory))
        {
            return Problem("StorageOptions.RootDirectory is not configured.");
        }

        // FilePath 是相对于 RootDirectory 的路径
        var physicalPath = Path.Combine(
            _storageOptions.RootDirectory,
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
}

