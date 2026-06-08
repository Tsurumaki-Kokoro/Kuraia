using IllustrationManagerBackend.Application.Tags;
using IllustrationManagerBackend.Services.Tags;
using Microsoft.AspNetCore.Mvc;

namespace IllustrationManagerBackend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TagsController : ControllerBase
{
    private readonly ITagService _tagService;

    public TagsController(ITagService tagService)
    {
        _tagService = tagService;
    }

    [HttpGet]
    public async Task<ActionResult> GetTags(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? category = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken cancellationToken = default)
    {
        var query = new TagQueryParameters
        {
            Page = page,
            PageSize = pageSize,
            Search = search,
            Category = category,
            SortBy = sortBy,
            SortDirection = sortDirection
        };

        var result = await _tagService.GetTagsAsync(query, cancellationToken);
        return Ok(result);
    }

    [HttpGet("categories")]
    public async Task<ActionResult<List<string>>> GetCategories(CancellationToken cancellationToken = default)
    {
        var categories = await _tagService.GetCategoriesAsync(cancellationToken);
        return Ok(categories);
    }

    [HttpPost]
    public async Task<ActionResult<TagListItemDto>> CreateTag(
        [FromBody] CreateTagRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var tag = await _tagService.CreateTagAsync(request, cancellationToken);
            return CreatedAtAction(nameof(GetTags), new { }, tag);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<TagListItemDto>> UpdateTag(
        [FromRoute] Guid id,
        [FromBody] UpdateTagRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var tag = await _tagService.UpdateTagAsync(id, request, cancellationToken);
            if (tag is null) return NotFound();
            return Ok(tag);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteTag(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
    {
        var success = await _tagService.DeleteTagAsync(id, cancellationToken);
        if (!success) return NotFound();
        return NoContent();
    }
}
