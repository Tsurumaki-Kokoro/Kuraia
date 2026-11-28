using IllustrationManagerBackend.Application.Illustrations;
using IllustrationManagerBackend.Application.Initialization;
using IllustrationManagerBackend.Services.Initialization;
using Microsoft.AspNetCore.Mvc;

namespace IllustrationManagerBackend.Controllers;

[ApiController]
[Route("api/initialization")]
public class InitializationController : ControllerBase
{
    private readonly ILibraryInitializationService _initializationService;

    public InitializationController(ILibraryInitializationService initializationService)
    {
        _initializationService = initializationService;
    }

    [HttpGet("overview")]
    [ProducesResponseType(typeof(InitializationOverviewDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InitializationOverviewDto>> GetOverview(CancellationToken cancellationToken)
    {
        var overview = await _initializationService.GetOverviewAsync(cancellationToken);
        return Ok(overview);
    }

    [HttpGet("runs/{id:guid}")]
    [ProducesResponseType(typeof(InitializationRunDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InitializationRunDto>> GetRunById(Guid id, CancellationToken cancellationToken)
    {
        var run = await _initializationService.GetRunByIdAsync(id, cancellationToken);
        return run == null ? NotFound() : Ok(run);
    }

    [HttpGet("runs/{id:guid}/items")]
    [ProducesResponseType(typeof(PagedResult<InitializationItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<InitializationItemDto>>> GetItems(
        Guid id,
        [FromQuery] InitializationItemQueryParameters query,
        CancellationToken cancellationToken)
    {
        var result = await _initializationService.GetItemsAsync(id, query, cancellationToken);
        return Ok(result);
    }

    [HttpPost("runs")]
    [ProducesResponseType(typeof(InitializationRunDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<InitializationRunDto>> StartRun(
        [FromBody] StartInitializationRunRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var run = await _initializationService.StartRunAsync(request, cancellationToken);
            return CreatedAtAction(nameof(GetRunById), new { id = run.Id }, run);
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

    [HttpPost("runs/{id:guid}/pause")]
    [ProducesResponseType(typeof(InitializationRunDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<InitializationRunDto>> PauseRun(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var run = await _initializationService.PauseRunAsync(id, cancellationToken);
            return run == null ? NotFound() : Ok(run);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
    }

    [HttpPost("runs/{id:guid}/resume")]
    [ProducesResponseType(typeof(InitializationRunDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<InitializationRunDto>> ResumeRun(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var run = await _initializationService.ResumeRunAsync(id, cancellationToken);
            return run == null ? NotFound() : Ok(run);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
    }

    [HttpPost("runs/{id:guid}/cancel")]
    [ProducesResponseType(typeof(InitializationRunDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InitializationRunDto>> CancelRun(Guid id, CancellationToken cancellationToken)
    {
        var run = await _initializationService.CancelRunAsync(id, cancellationToken);
        return run == null ? NotFound() : Ok(run);
    }

    [HttpPost("runs/{id:guid}/retry-failed")]
    [ProducesResponseType(typeof(InitializationRunDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<InitializationRunDto>> RetryFailed(
        Guid id,
        [FromBody] RetryInitializationFailedRequest? request,
        CancellationToken cancellationToken)
    {
        try
        {
            var run = await _initializationService.RetryFailedAsync(
                id,
                request ?? new RetryInitializationFailedRequest(),
                cancellationToken);
            return run == null ? NotFound() : Ok(run);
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
}
