using System.Text.Json;
using Kuraia.Backend.Application.Import;
using Kuraia.Backend.Application.Jobs;
using Kuraia.Backend.Services.Initialization;
using Kuraia.Backend.Services.Jobs;
using Kuraia.Backend.Services.Paths;
using Microsoft.AspNetCore.Mvc;

namespace Kuraia.Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ImportController : ControllerBase
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IBackgroundJobService _jobService;
    private readonly ILibraryInitializationService _initializationService;
    private readonly IStoragePathResolver _storagePathResolver;

    public ImportController(
        IBackgroundJobService jobService,
        ILibraryInitializationService initializationService,
        IStoragePathResolver storagePathResolver)
    {
        _jobService = jobService;
        _initializationService = initializationService;
        _storagePathResolver = storagePathResolver;
    }

    [HttpPost("run")]
    public async Task<IActionResult> RunImport(
        [FromQuery] List<string>? targetRoots = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await _initializationService.EnsureManualImportAllowedAsync(cancellationToken);

            string? payloadJson = null;
            if (targetRoots is { Count: > 0 })
            {
                var configuredRoots = _storagePathResolver.GetConfiguredRoots();
                var normalizedRoots = new List<string>();
                foreach (var rawName in targetRoots.Where(r => !string.IsNullOrWhiteSpace(r)))
                {
                    var matched = configuredRoots.FirstOrDefault(r =>
                        string.Equals(r.Name, rawName.Trim(), StringComparison.OrdinalIgnoreCase));
                    if (matched == null)
                    {
                        return BadRequest(new { error = $"Target library '{rawName.Trim()}' does not exist." });
                    }
                    if (!normalizedRoots.Contains(matched.Name, StringComparer.OrdinalIgnoreCase))
                    {
                        normalizedRoots.Add(matched.Name);
                    }
                }

                if (normalizedRoots.Count > 0)
                {
                    payloadJson = JsonSerializer.Serialize(
                        new RunImportJobRequest { TargetRoots = normalizedRoots },
                        JsonOptions);
                }
            }

            var job = await _jobService.EnqueueAsync(BackgroundJobTypes.Import, payloadJson, cancellationToken);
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
