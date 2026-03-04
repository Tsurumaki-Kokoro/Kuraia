using IllustrationManagerBackend.Services.Import;
using Microsoft.AspNetCore.Mvc;

namespace IllustrationManagerBackend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ImportController : ControllerBase
{
    private readonly IImportJobQueue _jobQueue;

    public ImportController(IImportJobQueue jobQueue)
    {
        _jobQueue = jobQueue;
    }

    [HttpPost("run")]
    public IActionResult RunImport()
    {
        var job = _jobQueue.Enqueue();
        var location = Url.ActionLink(nameof(GetStatus), values: new { id = job.Id });

        return Accepted(location, new
        {
            job.Id,
            job.Status,
            job.QueuedAt
        });
    }

    [HttpGet("status/{id:guid}")]
    public IActionResult GetStatus(Guid id)
    {
        var job = _jobQueue.GetJob(id);
        if (job is null)
        {
            return NotFound();
        }

        return Ok(job);
    }
}

