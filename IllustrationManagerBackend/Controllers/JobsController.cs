using IllustrationManagerBackend.Application.Jobs;
using IllustrationManagerBackend.Services.Initialization;
using IllustrationManagerBackend.Services.Jobs;
using Microsoft.AspNetCore.Mvc;

namespace IllustrationManagerBackend.Controllers;

[ApiController]
[Route("api/jobs")]
public class JobsController : ControllerBase
{
    private readonly IBackgroundJobService _jobService;
    private readonly ILibraryInitializationService _initializationService;

    public JobsController(
        IBackgroundJobService jobService,
        ILibraryInitializationService initializationService)
    {
        _jobService = jobService;
        _initializationService = initializationService;
    }

    [HttpGet]
    public async Task<ActionResult> GetJobs(
        [FromQuery] BackgroundJobQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        var result = await _jobService.GetJobsAsync(query, cancellationToken);
        return Ok(result);
    }

    [HttpGet("active")]
    public async Task<ActionResult<List<BackgroundJobDto>>> GetActiveJobs(CancellationToken cancellationToken = default)
    {
        var jobs = await _jobService.GetActiveJobsAsync(cancellationToken);
        return Ok(jobs);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<BackgroundJobDto>> GetJob(Guid id, CancellationToken cancellationToken = default)
    {
        var job = await _jobService.GetJobByIdAsync(id, cancellationToken);
        if (job is null)
        {
            return NotFound();
        }

        return Ok(job);
    }

    [HttpPost("{id:guid}/cancel")]
    public async Task<ActionResult<BackgroundJobDto>> CancelJob(Guid id, CancellationToken cancellationToken = default)
    {
        var job = await _jobService.CancelJobAsync(id, cancellationToken);
        if (job is null)
        {
            return NotFound();
        }

        return Ok(job);
    }

    [HttpPost("missing-scan")]
    public async Task<IActionResult> EnqueueMissingScan(CancellationToken cancellationToken = default)
    {
        try
        {
            await _initializationService.EnsureMissingScanAllowedAsync(cancellationToken);
            var job = await _jobService.EnqueueAsync(BackgroundJobTypes.MissingScan, null, cancellationToken);
            var location = Url.ActionLink(nameof(GetJob), values: new { id = job.Id });
            return Accepted(location, job);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
    }
}
