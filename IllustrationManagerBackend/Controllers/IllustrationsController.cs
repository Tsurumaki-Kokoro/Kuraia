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

    public IllustrationsController(IIllustrationQueryService illustrationQueryService)
    {
        _illustrationQueryService = illustrationQueryService;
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
            Search = searchText
        };

        var result = await _illustrationQueryService.GetIllustrationsAsync(query, cancellationToken);
        return Ok(result);
    }
}

