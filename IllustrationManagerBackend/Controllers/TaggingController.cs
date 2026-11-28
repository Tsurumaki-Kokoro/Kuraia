using System.Text.Json;
using IllustrationManagerBackend.Application.Jobs;
using IllustrationManagerBackend.Application.Tagging;
using IllustrationManagerBackend.Services.Jobs;
using IllustrationManagerBackend.Services.Tagging;
using Microsoft.AspNetCore.Mvc;

namespace IllustrationManagerBackend.Controllers;

[ApiController]
[Route("api/tagging")]
public class TaggingController : ControllerBase
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IAutoTaggingService _autoTaggingService;
    private readonly IBackgroundJobService _jobService;

    public TaggingController(
        IAutoTaggingService autoTaggingService,
        IBackgroundJobService jobService)
    {
        _autoTaggingService = autoTaggingService;
        _jobService = jobService;
    }

    [HttpGet("status")]
    public async Task<ActionResult<AutoTaggingStatusDto>> GetStatus(CancellationToken cancellationToken = default)
    {
        var status = await _autoTaggingService.GetStatusAsync(cancellationToken);
        return Ok(status);
    }

    [HttpPost("jobs")]
    public async Task<IActionResult> EnqueueAutoTaggingJob(
        [FromBody] RunAutoTaggingJobRequest? request,
        CancellationToken cancellationToken = default)
    {
        if (request?.IllustrationIds is not { Count: > 0 })
        {
            return Conflict(new
            {
                error = "Full-library auto-tagging is managed by the Initialization pipeline. Use /api/initialization/runs or provide illustrationIds for targeted tagging."
            });
        }

        var status = await _autoTaggingService.GetStatusAsync(cancellationToken);
        if (!status.Enabled || !status.IsReady)
        {
            return BadRequest(new { error = status.Reason ?? "Auto-tagging model is not ready." });
        }

        try
        {
            var payloadJson = JsonSerializer.Serialize(request, JsonOptions);
            var job = await _jobService.EnqueueAsync(BackgroundJobTypes.PixaiTag, payloadJson, cancellationToken);
            return Accepted($"/api/jobs/{job.Id}", job);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
    }
}
