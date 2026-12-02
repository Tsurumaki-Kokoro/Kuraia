using System.Text;
using Kuraia.Backend.Application.Tags;
using Kuraia.Backend.Services.Tags;
using Microsoft.AspNetCore.Mvc;

namespace Kuraia.Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TagsController : ControllerBase
{
    private readonly ITagService _tagService;
    private readonly ITagGlossaryService _glossaryService;

    public TagsController(ITagService tagService, ITagGlossaryService glossaryService)
    {
        _tagService = tagService;
        _glossaryService = glossaryService;
    }

    [HttpGet]
    public async Task<ActionResult> GetTags(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? category = null,
        [FromQuery] string? source = null,
        [FromQuery] bool? untranslatedOnly = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        [FromQuery] List<Guid>? ids = null,
        CancellationToken cancellationToken = default)
    {
        var query = new TagQueryParameters
        {
            Page = page,
            PageSize = pageSize,
            Search = search,
            Category = category,
            Source = source,
            UntranslatedOnly = untranslatedOnly,
            SortBy = sortBy,
            SortDirection = sortDirection,
            Ids = ids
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

    [HttpGet("glossary/status")]
    public async Task<ActionResult<TagGlossaryStatusDto>> GetGlossaryStatus(CancellationToken cancellationToken = default)
    {
        var status = await _glossaryService.GetStatusAsync(cancellationToken);
        return Ok(status);
    }

    [HttpPost("glossary/upload")]
    [RequestSizeLimit(100 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 100 * 1024 * 1024)]
    public async Task<ActionResult<TagGlossaryApplyResultDto>> UploadGlossary(
        [FromForm] IFormFile? file,
        [FromForm] string defaultLocale = "zh-CN",
        [FromForm] bool applyImmediately = true,
        [FromForm] bool overwriteExisting = false,
        [FromForm] bool overwriteManual = false,
        CancellationToken cancellationToken = default)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest(new { error = "Glossary file is required." });
        }

        try
        {
            await using var stream = file.OpenReadStream();
            var result = await _glossaryService.UploadAndOptionallyApplyAsync(
                file.FileName,
                stream,
                defaultLocale,
                applyImmediately,
                overwriteExisting,
                overwriteManual,
                cancellationToken);
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("glossary/apply")]
    public async Task<ActionResult<TagGlossaryApplyResultDto>> ApplyGlossary(
        [FromBody] TagGlossaryApplyRequest? request,
        CancellationToken cancellationToken = default)
    {
        var req = request ?? new TagGlossaryApplyRequest();
        var result = await _glossaryService.ReloadAndApplyAsync(req.OverwriteExisting, req.OverwriteManual, cancellationToken);
        return Ok(result);
    }

    [HttpDelete("glossary/files/{fileName}")]
    public async Task<IActionResult> DeleteGlossaryFile(
        [FromRoute] string fileName,
        CancellationToken cancellationToken = default)
    {
        var deleted = await _glossaryService.DeleteFileAsync(fileName, cancellationToken);
        if (!deleted) return NotFound();
        return NoContent();
    }

    [HttpGet("glossary/untranslated")]
    public async Task<IActionResult> ExportUntranslated(
        [FromQuery] string locale = "zh-CN",
        [FromQuery] string format = "csv",
        CancellationToken cancellationToken = default)
    {
        var (content, contentType, fileName) = await _glossaryService.ExportUntranslatedAsync(locale, format, cancellationToken);
        return File(Encoding.UTF8.GetBytes(content), contentType, fileName);
    }
}
