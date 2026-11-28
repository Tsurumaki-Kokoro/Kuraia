using IllustrationManagerBackend.Application.Jobs;
using IllustrationManagerBackend.Services.Initialization;
using IllustrationManagerBackend.Services.Jobs;
using Microsoft.AspNetCore.Mvc;

namespace IllustrationManagerBackend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ImportController : ControllerBase
{
    private readonly IBackgroundJobService _jobService;
    private readonly ILibraryInitializationService _initializationService;

    public ImportController(
        IBackgroundJobService jobService,
        ILibraryInitializationService initializationService)
    {
        _jobService = jobService;
        _initializationService = initializationService;
    }

    [HttpPost("run")]
    public async Task<IActionResult> RunImport(CancellationToken cancellationToken = default)
    {
        try
        {
            await _initializationService.EnsureManualImportAllowedAsync(cancellationToken);
            var job = await _jobService.EnqueueAsync(BackgroundJobTypes.Import, null, cancellationToken);
            var location = Url.ActionLink(nameof(GetStatus), values: new { id = job.Id });
            return Accepted(location, job);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
    }

    [HttpGet("status/{id:guid}")]
    public async Task<IActionResult> GetStatus(Guid id, CancellationToken cancellationToken = default)
    {
        var job = await _jobService.GetJobByIdAsync(id, cancellationToken);
        if (job is null)
        {
            return NotFound();
        }

        return Ok(job);
    }
}
