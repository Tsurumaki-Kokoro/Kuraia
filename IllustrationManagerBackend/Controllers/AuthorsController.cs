using IllustrationManagerBackend.Application.Authors;
using IllustrationManagerBackend.Configuration;
using IllustrationManagerBackend.Infrastructure.Persistence;
using IllustrationManagerBackend.Services.Authors;
using IllustrationManagerBackend.Services.Paths;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace IllustrationManagerBackend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthorsController : ControllerBase
{
    private readonly IAuthorService _authorService;
    private readonly AppDbContext _dbContext;
    private readonly IThumbnailPathService _thumbnailPathService;
    private readonly StorageOptions _storageOptions;

    public AuthorsController(
        IAuthorService authorService,
        AppDbContext dbContext,
        IThumbnailPathService thumbnailPathService,
        IOptions<StorageOptions> storageOptions)
    {
        _authorService = authorService;
        _dbContext = dbContext;
        _thumbnailPathService = thumbnailPathService;
        _storageOptions = storageOptions.Value;
    }

    [HttpGet]
    public async Task<ActionResult> GetAuthors(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken cancellationToken = default)
    {
        var query = new AuthorQueryParameters
        {
            Page = page,
            PageSize = pageSize,
            Search = search,
            SortBy = sortBy,
            SortDirection = sortDirection
        };

        var result = await _authorService.GetAuthorsAsync(query, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<AuthorDetailDto>> GetAuthorById(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
    {
        var author = await _authorService.GetAuthorByIdAsync(id, cancellationToken);
        if (author is null) return NotFound();
        return Ok(author);
    }

    [HttpPost]
    public async Task<ActionResult<AuthorDetailDto>> CreateAuthor(
        [FromBody] CreateAuthorRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var author = await _authorService.CreateAuthorAsync(request, cancellationToken);
            return CreatedAtAction(nameof(GetAuthorById), new { id = author.Id }, author);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<AuthorDetailDto>> UpdateAuthor(
        [FromRoute] Guid id,
        [FromBody] UpdateAuthorRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var author = await _authorService.UpdateAuthorAsync(id, request, cancellationToken);
            if (author is null) return NotFound();
            return Ok(author);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteAuthor(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
    {
        var success = await _authorService.DeleteAuthorAsync(id, cancellationToken);
        if (!success) return NotFound();
        return NoContent();
    }

    [HttpGet("{id:guid}/avatar")]
    public async Task<IActionResult> GetAuthorAvatar(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
    {
        var avatarPath = await _dbContext.Authors
            .AsNoTracking()
            .Where(a => a.Id == id)
            .Select(a => a.AvatarPath)
            .FirstOrDefaultAsync(cancellationToken);

        var dataRoot = _storageOptions.ResolveDataRoot();
        if (string.IsNullOrWhiteSpace(avatarPath) || string.IsNullOrWhiteSpace(dataRoot))
        {
            return NotFound();
        }

        string physicalPath;
        try
        {
            physicalPath = Path.GetFullPath(_thumbnailPathService.GetDataPhysicalPath(avatarPath));
        }
        catch
        {
            return NotFound();
        }

        var rootFull = Path.GetFullPath(dataRoot)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;

        var comparison = OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        if (!physicalPath.StartsWith(rootFull, comparison) || !System.IO.File.Exists(physicalPath))
        {
            return NotFound();
        }

        var ext = Path.GetExtension(physicalPath).ToLowerInvariant();
        var contentType = ext switch
        {
            ".png" => "image/png",
            ".webp" => "image/webp",
            ".gif" => "image/gif",
            _ => "image/jpeg"
        };

        Response.Headers.CacheControl = "public, max-age=86400";
        return PhysicalFile(physicalPath, contentType);
    }
}
