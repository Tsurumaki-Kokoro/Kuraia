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
}
