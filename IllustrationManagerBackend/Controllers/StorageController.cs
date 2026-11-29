using IllustrationManagerBackend.Application.Storage;
using IllustrationManagerBackend.Services.Initialization;
using IllustrationManagerBackend.Services.Storage;
using Microsoft.AspNetCore.Mvc;

namespace IllustrationManagerBackend.Controllers;

[ApiController]
[Route("api/storage-roots")]
public class StorageController : ControllerBase
{
    private readonly IStorageService _storageService;
    private readonly ILibraryInitializationService _initializationService;

    public StorageController(
        IStorageService storageService,
        ILibraryInitializationService initializationService)
    {
        _storageService = storageService;
        _initializationService = initializationService;
    }

    [HttpGet]
    public async Task<ActionResult<List<StorageRootStatDto>>> GetRootStats(CancellationToken cancellationToken = default)
    {
        var stats = await _storageService.GetRootStatsAsync(cancellationToken);
        return Ok(stats);
    }

    [HttpPost("scan-missing")]
    public async Task<ActionResult<ScanMissingResultDto>> ScanMissing(CancellationToken cancellationToken = default)
    {
        try
        {
            await _initializationService.EnsureMissingScanAllowedAsync(cancellationToken);
            var result = await _storageService.ScanMissingFilesAsync(null, cancellationToken);
            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
    }

    [HttpGet("{rootName}/browse")]
    public async Task<ActionResult<BrowseResultDto>> BrowseDirectory(
        [FromRoute] string rootName,
        [FromQuery] string path = "",
        CancellationToken cancellationToken = default)
    {
        var result = await _storageService.BrowseDirectoryAsync(rootName, path, cancellationToken);
        if (result is null) return NotFound();
        return Ok(result);
    }

    [HttpGet("media-browse")]
    public async Task<ActionResult<MediaBrowseResultDto>> BrowseMediaDirectories(
        [FromQuery] string? path = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _storageService.BrowseMediaDirectoriesAsync(path, cancellationToken);
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost]
    public async Task<ActionResult<StorageRootStatDto>> CreateRoot(
        [FromBody] CreateStorageRootRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var created = await _storageService.CreateRootAsync(request, cancellationToken);
            return CreatedAtAction(nameof(GetRootStats), new { name = created.Name }, created);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
    }

    [HttpPut("{rootName}")]
    public async Task<ActionResult<StorageRootStatDto>> UpdateRoot(
        [FromRoute] string rootName,
        [FromBody] UpdateStorageRootRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var updated = await _storageService.UpdateRootAsync(rootName, request, cancellationToken);
            return updated == null ? NotFound() : Ok(updated);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
    }

    [HttpDelete("{rootName}")]
    public async Task<ActionResult<DeleteStorageRootResultDto>> DeleteRoot(
        [FromRoute] string rootName,
        [FromQuery] bool purgeDatabaseRecords = false,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _storageService.DeleteRootAsync(rootName, purgeDatabaseRecords, cancellationToken);
            return result == null ? NotFound() : Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
    }
}
