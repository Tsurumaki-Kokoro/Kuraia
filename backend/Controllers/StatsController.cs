using Kuraia.Backend.Application.Stats;
using Kuraia.Backend.Services.Stats;
using Microsoft.AspNetCore.Mvc;

namespace Kuraia.Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class StatsController : ControllerBase
{
    private readonly IStatsService _statsService;

    public StatsController(IStatsService statsService)
    {
        _statsService = statsService;
    }

    [HttpGet]
    public async Task<ActionResult<StatsDto>> GetStats(CancellationToken cancellationToken = default)
    {
        var stats = await _statsService.GetStatsAsync(cancellationToken);
        return Ok(stats);
    }
}
