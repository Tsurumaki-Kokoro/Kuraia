using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using IllustrationManagerBackend.Application.Illustrations;
using IllustrationManagerBackend.Services.Illustrations;
using Microsoft.AspNetCore.Mvc;

namespace IllustrationManagerBackend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class IllustrationsController : ControllerBase
{
    private readonly IIllustrationQueryService _illustrationQueryService;
    private readonly IIllustrationCommandService _illustrationCommandService;

    public IllustrationsController(
        IIllustrationQueryService illustrationQueryService,
        IIllustrationCommandService illustrationCommandService)
    {
        _illustrationQueryService = illustrationQueryService;
        _illustrationCommandService = illustrationCommandService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<IllustrationListItemDto>>> GetIllustrations(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        [FromQuery] List<Guid>? tagIds = null,
        [FromQuery] List<string>? tagNames = null,
        [FromQuery] string? category = null,
        [FromQuery] bool? isFavorite = null,
        [FromQuery(Name = "search")] string? searchText = null,
        [FromQuery] bool includeDeleted = false,
        CancellationToken cancellationToken = default)
    {
        var query = new IllustrationQueryParameters
        {
            Page = page,
            PageSize = pageSize,
            SortBy = sortBy,
            SortDirection = sortDirection,
            TagIds = tagIds,
            TagNames = tagNames,
            Category = category,
            IsFavorite = isFavorite,
            Search = searchText,
            IncludeDeleted = includeDeleted,
            OnlyDeleted = false
        };

        var result = await _illustrationQueryService.GetIllustrationsAsync(query, cancellationToken);
        return Ok(result);
    }

    [HttpGet("trash")]
    public async Task<ActionResult<PagedResult<IllustrationListItemDto>>> GetDeletedIllustrations(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        [FromQuery] List<Guid>? tagIds = null,
        [FromQuery] List<string>? tagNames = null,
        [FromQuery] string? category = null,
        [FromQuery] bool? isFavorite = null,
        [FromQuery(Name = "search")] string? searchText = null,
        CancellationToken cancellationToken = default)
    {
        var query = new IllustrationQueryParameters
        {
            Page = page,
            PageSize = pageSize,
            SortBy = sortBy,
            SortDirection = sortDirection,
            TagIds = tagIds,
            TagNames = tagNames,
            Category = category,
            IsFavorite = isFavorite,
            Search = searchText,
            IncludeDeleted = false,
            OnlyDeleted = true
        };

        var result = await _illustrationQueryService.GetIllustrationsAsync(query, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<IllustrationDetailDto>> GetIllustrationById(
        [FromRoute] Guid id,
        [FromQuery] bool includeDeleted = false,
        CancellationToken cancellationToken = default)
    {
        var illustration = await _illustrationQueryService.GetIllustrationByIdAsync(id, includeDeleted, cancellationToken);

        if (illustration is null)
        {
            return NotFound();
        }

        return Ok(illustration);
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteIllustration(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
    {
        var deletedBy = User?.Identity?.Name;

        var success = await _illustrationCommandService.SoftDeleteIllustrationAsync(id, deletedBy, cancellationToken);
        if (!success)
        {
            return NotFound();
        }

        return NoContent();
    }

    [HttpPost("{id}/restore")]
    public async Task<IActionResult> RestoreIllustration(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
    {
        var success = await _illustrationCommandService.RestoreIllustrationAsync(id, cancellationToken);
        if (!success)
        {
            return NotFound();
        }

        return NoContent();
    }
}
