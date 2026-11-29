using IllustrationManagerBackend.Application.Duplicates;
using IllustrationManagerBackend.Application.Jobs;
using IllustrationManagerBackend.Services.Duplicates;
using IllustrationManagerBackend.Services.Initialization;
using IllustrationManagerBackend.Services.Jobs;
using Microsoft.AspNetCore.Mvc;

namespace IllustrationManagerBackend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DuplicatesController : ControllerBase
{
    private readonly IDuplicateService _duplicateService;
    private readonly IBackgroundJobService _jobService;
    private readonly ILibraryInitializationService _initializationService;

    public DuplicatesController(
        IDuplicateService duplicateService,
        IBackgroundJobService jobService,
        ILibraryInitializationService initializationService)
    {
        _duplicateService = duplicateService;
        _jobService = jobService;
        _initializationService = initializationService;
    }

    [HttpGet]
    public async Task<ActionResult<DuplicatePageResponseDto>> GetDuplicates(
        [FromQuery] DuplicateQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        var page = await _duplicateService.GetDuplicateGroupsPageAsync(query, cancellationToken);
        return Ok(page);
    }

    [HttpPost("scan")]
    public async Task<IActionResult> EnqueueDuplicateScan(CancellationToken cancellationToken = default)
    {
        try
        {
            await _initializationService.EnsureMissingScanAllowedAsync(cancellationToken);
            var job = await _jobService.EnqueueAsync(BackgroundJobTypes.DuplicateScan, null, cancellationToken);
            return Accepted($"/api/jobs/{job.Id}", job);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
    }

    [HttpPost("resolve")]
    public async Task<ActionResult<ResolveDuplicatesResultDto>> ResolveDuplicates(
        [FromBody] ResolveDuplicatesRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _duplicateService.ResolveDuplicatesAsync(request, cancellationToken);
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }
}
