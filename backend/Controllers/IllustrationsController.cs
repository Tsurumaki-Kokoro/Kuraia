using Kuraia.Backend.Application.Illustrations;
using Kuraia.Backend.Services.Illustrations;
using Microsoft.AspNetCore.Mvc;

namespace Kuraia.Backend.Controllers;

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
        [FromQuery] string? tagMatchMode = null,
        [FromQuery] string? tagSource = null,
        [FromQuery] List<Guid>? excludeTagIds = null,
        [FromQuery] string? category = null,
        [FromQuery] bool? isFavorite = null,
        [FromQuery(Name = "search")] string? searchText = null,
        [FromQuery] List<Guid>? authorIds = null,
        [FromQuery] List<string>? authorNames = null,
        [FromQuery] string? source = null,
        [FromQuery] bool? hasMissingFiles = null,
        [FromQuery] bool? hasDuplicates = null,
        [FromQuery] bool? untagged = null,
        [FromQuery] bool? unattributed = null,
        [FromQuery] string? rating = null,
        [FromQuery] bool? excludeExplicit = null,
        [FromQuery] bool? autoTagged = null,
        [FromQuery] string? pixivSyncStatus = null,
        [FromQuery] string? orientation = null,
        [FromQuery] int? minLongEdge = null,
        [FromQuery] int? maxLongEdge = null,
        [FromQuery] int? minWidth = null,
        [FromQuery] int? minHeight = null,
        [FromQuery] List<string>? extensions = null,
        [FromQuery] bool? hasMultipleFiles = null,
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
            TagMatchMode = tagMatchMode,
            TagSource = tagSource,
            ExcludeTagIds = excludeTagIds,
            Category = category,
            IsFavorite = isFavorite,
            Search = searchText,
            IncludeDeleted = includeDeleted,
            OnlyDeleted = false,
            AuthorIds = authorIds,
            AuthorNames = authorNames,
            Source = source,
            HasMissingFiles = hasMissingFiles,
            HasDuplicates = hasDuplicates,
            Untagged = untagged,
            Unattributed = unattributed,
            Rating = rating,
            ExcludeExplicit = excludeExplicit,
            AutoTagged = autoTagged,
            PixivSyncStatus = pixivSyncStatus,
            Orientation = orientation,
            MinLongEdge = minLongEdge,
            MaxLongEdge = maxLongEdge,
            MinWidth = minWidth,
            MinHeight = minHeight,
            Extensions = extensions,
            HasMultipleFiles = hasMultipleFiles
        };

        var result = await _illustrationQueryService.GetIllustrationsAsync(query, cancellationToken);
        return Ok(result);
    }

    [HttpGet("timeline")]
    public async Task<ActionResult<IllustrationTimelineResultDto>> GetIllustrationsTimeline(
        [FromQuery] int? fromYear = null,
        [FromQuery] int? fromMonth = null,
        [FromQuery] List<Guid>? tagIds = null,
        [FromQuery] List<string>? tagNames = null,
        [FromQuery] string? tagMatchMode = null,
        [FromQuery] string? tagSource = null,
        [FromQuery] List<Guid>? excludeTagIds = null,
        [FromQuery] string? category = null,
        [FromQuery] bool? isFavorite = null,
        [FromQuery(Name = "search")] string? searchText = null,
        [FromQuery] List<Guid>? authorIds = null,
        [FromQuery] List<string>? authorNames = null,
        [FromQuery] string? source = null,
        [FromQuery] bool? hasMissingFiles = null,
        [FromQuery] bool? hasDuplicates = null,
        [FromQuery] bool? untagged = null,
        [FromQuery] bool? unattributed = null,
        [FromQuery] string? rating = null,
        [FromQuery] bool? excludeExplicit = null,
        [FromQuery] bool? autoTagged = null,
        [FromQuery] string? pixivSyncStatus = null,
        [FromQuery] string? orientation = null,
        [FromQuery] int? minLongEdge = null,
        [FromQuery] int? maxLongEdge = null,
        [FromQuery] int? minWidth = null,
        [FromQuery] int? minHeight = null,
        [FromQuery] List<string>? extensions = null,
        [FromQuery] bool? hasMultipleFiles = null,
        [FromQuery] bool includeDeleted = false,
        CancellationToken cancellationToken = default)
    {
        var query = new IllustrationQueryParameters
        {
            Page = 1,
            PageSize = int.MaxValue,
            SortBy = "createdAt",
            SortDirection = "desc",
            TagIds = tagIds,
            TagNames = tagNames,
            TagMatchMode = tagMatchMode,
            TagSource = tagSource,
            ExcludeTagIds = excludeTagIds,
            Category = category,
            IsFavorite = isFavorite,
            Search = searchText,
            IncludeDeleted = includeDeleted,
            OnlyDeleted = false,
            FromYear = fromYear,
            FromMonth = fromMonth,
            AuthorIds = authorIds,
            AuthorNames = authorNames,
            Source = source,
            HasMissingFiles = hasMissingFiles,
            HasDuplicates = hasDuplicates,
            Untagged = untagged,
            Unattributed = unattributed,
            Rating = rating,
            ExcludeExplicit = excludeExplicit,
            AutoTagged = autoTagged,
            PixivSyncStatus = pixivSyncStatus,
            Orientation = orientation,
            MinLongEdge = minLongEdge,
            MaxLongEdge = maxLongEdge,
            MinWidth = minWidth,
            MinHeight = minHeight,
            Extensions = extensions,
            HasMultipleFiles = hasMultipleFiles
        };

        var paged = await _illustrationQueryService.GetIllustrationsTimelineAsync(query, cancellationToken);
        return Ok(paged.Items.FirstOrDefault() ?? new IllustrationTimelineResultDto());
    }

    [HttpGet("timeline/window")]
    public async Task<ActionResult<IllustrationTimelineWindowDto>> GetIllustrationsTimelineWindow(
        [FromQuery] int? cursorYear = null,
        [FromQuery] int? cursorMonth = null,
        [FromQuery] int? takeMonths = null,
        [FromQuery] int? fromYear = null,
        [FromQuery] int? fromMonth = null,
        [FromQuery] string? direction = null,
        [FromQuery] DateTimeOffset? cursorCreatedAt = null,
        [FromQuery] Guid? cursorId = null,
        [FromQuery] int? limit = null,
        [FromQuery] List<Guid>? tagIds = null,
        [FromQuery] List<string>? tagNames = null,
        [FromQuery] string? tagMatchMode = null,
        [FromQuery] string? tagSource = null,
        [FromQuery] List<Guid>? excludeTagIds = null,
        [FromQuery] string? category = null,
        [FromQuery] bool? isFavorite = null,
        [FromQuery(Name = "search")] string? searchText = null,
        [FromQuery] List<Guid>? authorIds = null,
        [FromQuery] List<string>? authorNames = null,
        [FromQuery] string? source = null,
        [FromQuery] bool? hasMissingFiles = null,
        [FromQuery] bool? hasDuplicates = null,
        [FromQuery] bool? untagged = null,
        [FromQuery] bool? unattributed = null,
        [FromQuery] string? rating = null,
        [FromQuery] bool? excludeExplicit = null,
        [FromQuery] bool? autoTagged = null,
        [FromQuery] string? pixivSyncStatus = null,
        [FromQuery] string? orientation = null,
        [FromQuery] int? minLongEdge = null,
        [FromQuery] int? maxLongEdge = null,
        [FromQuery] int? minWidth = null,
        [FromQuery] int? minHeight = null,
        [FromQuery] List<string>? extensions = null,
        [FromQuery] bool? hasMultipleFiles = null,
        [FromQuery] bool includeDeleted = false,
        CancellationToken cancellationToken = default)
    {
        var query = new IllustrationQueryParameters
        {
            Page = 1,
            PageSize = int.MaxValue,
            SortBy = "createdAt",
            SortDirection = "desc",
            TagIds = tagIds,
            TagNames = tagNames,
            TagMatchMode = tagMatchMode,
            TagSource = tagSource,
            ExcludeTagIds = excludeTagIds,
            Category = category,
            IsFavorite = isFavorite,
            Search = searchText,
            IncludeDeleted = includeDeleted,
            OnlyDeleted = false,
            FromYear = fromYear,
            FromMonth = fromMonth,
            CursorYear = cursorYear,
            CursorMonth = cursorMonth,
            TakeMonths = takeMonths,
            Direction = direction,
            CursorCreatedAt = cursorCreatedAt,
            CursorId = cursorId,
            Limit = limit,
            AuthorIds = authorIds,
            AuthorNames = authorNames,
            Source = source,
            HasMissingFiles = hasMissingFiles,
            HasDuplicates = hasDuplicates,
            Untagged = untagged,
            Unattributed = unattributed,
            Rating = rating,
            ExcludeExplicit = excludeExplicit,
            AutoTagged = autoTagged,
            PixivSyncStatus = pixivSyncStatus,
            Orientation = orientation,
            MinLongEdge = minLongEdge,
            MaxLongEdge = maxLongEdge,
            MinWidth = minWidth,
            MinHeight = minHeight,
            Extensions = extensions,
            HasMultipleFiles = hasMultipleFiles
        };

        var result = await _illustrationQueryService.GetIllustrationsTimelineWindowAsync(query, cancellationToken);
        return Ok(result);
    }

    [HttpGet("timeline/index")]
    public async Task<ActionResult<IllustrationTimelineIndexDto>> GetIllustrationsTimelineIndex(
        [FromQuery] List<Guid>? tagIds = null,
        [FromQuery] List<string>? tagNames = null,
        [FromQuery] string? tagMatchMode = null,
        [FromQuery] string? tagSource = null,
        [FromQuery] List<Guid>? excludeTagIds = null,
        [FromQuery] string? category = null,
        [FromQuery] bool? isFavorite = null,
        [FromQuery(Name = "search")] string? searchText = null,
        [FromQuery] List<Guid>? authorIds = null,
        [FromQuery] List<string>? authorNames = null,
        [FromQuery] string? source = null,
        [FromQuery] bool? hasMissingFiles = null,
        [FromQuery] bool? hasDuplicates = null,
        [FromQuery] bool? untagged = null,
        [FromQuery] bool? unattributed = null,
        [FromQuery] string? rating = null,
        [FromQuery] bool? excludeExplicit = null,
        [FromQuery] bool? autoTagged = null,
        [FromQuery] string? pixivSyncStatus = null,
        [FromQuery] string? orientation = null,
        [FromQuery] int? minLongEdge = null,
        [FromQuery] int? maxLongEdge = null,
        [FromQuery] int? minWidth = null,
        [FromQuery] int? minHeight = null,
        [FromQuery] List<string>? extensions = null,
        [FromQuery] bool? hasMultipleFiles = null,
        [FromQuery] bool includeDeleted = false,
        CancellationToken cancellationToken = default)
    {
        var query = new IllustrationQueryParameters
        {
            Page = 1,
            PageSize = int.MaxValue,
            SortBy = "createdAt",
            SortDirection = "desc",
            TagIds = tagIds,
            TagNames = tagNames,
            TagMatchMode = tagMatchMode,
            TagSource = tagSource,
            ExcludeTagIds = excludeTagIds,
            Category = category,
            IsFavorite = isFavorite,
            Search = searchText,
            IncludeDeleted = includeDeleted,
            OnlyDeleted = false,
            AuthorIds = authorIds,
            AuthorNames = authorNames,
            Source = source,
            HasMissingFiles = hasMissingFiles,
            HasDuplicates = hasDuplicates,
            Untagged = untagged,
            Unattributed = unattributed,
            Rating = rating,
            ExcludeExplicit = excludeExplicit,
            AutoTagged = autoTagged,
            PixivSyncStatus = pixivSyncStatus,
            Orientation = orientation,
            MinLongEdge = minLongEdge,
            MaxLongEdge = maxLongEdge,
            MinWidth = minWidth,
            MinHeight = minHeight,
            Extensions = extensions,
            HasMultipleFiles = hasMultipleFiles
        };

        var result = await _illustrationQueryService.GetIllustrationsTimelineIndexAsync(query, cancellationToken);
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
        [FromQuery] List<Guid>? authorIds = null,
        [FromQuery] List<string>? authorNames = null,
        [FromQuery] string? source = null,
        [FromQuery] bool? hasMissingFiles = null,
        [FromQuery] bool? hasDuplicates = null,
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
            OnlyDeleted = true,
            AuthorIds = authorIds,
            AuthorNames = authorNames,
            Source = source,
            HasMissingFiles = hasMissingFiles,
            HasDuplicates = hasDuplicates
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

    [HttpPut("{id}")]
    public async Task<ActionResult<IllustrationDetailDto>> UpdateIllustration(
        [FromRoute] Guid id,
        [FromBody] UpdateIllustrationRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await _illustrationCommandService.UpdateIllustrationAsync(id, request, cancellationToken);
        if (result is null) return NotFound();
        return Ok(result);
    }

    [HttpPost("bulk")]
    public async Task<ActionResult<BulkIllustrationResult>> BulkUpdateIllustrations(
        [FromBody] BulkIllustrationRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var deletedBy = User.Identity?.Name;
            var result = await _illustrationCommandService.BulkUpdateIllustrationsAsync(request, deletedBy, cancellationToken);
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteIllustration(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
    {
        var deletedBy = User.Identity?.Name;

        var success = await _illustrationCommandService.SoftDeleteIllustrationAsync(id, deletedBy, cancellationToken);
        if (!success)
        {
            return NotFound();
        }

        return NoContent();
    }

    [HttpDelete("{id}/permanent")]
    public async Task<ActionResult<HardDeleteIllustrationSummaryDto>> HardDeleteIllustration(
        [FromRoute] Guid id,
        [FromQuery] bool deletePhysicalFiles = false,
        CancellationToken cancellationToken = default)
    {
        var (result, summary) = await _illustrationCommandService.HardDeleteIllustrationAsync(id, deletePhysicalFiles, cancellationToken);

        return result switch
        {
            HardDeleteIllustrationResult.NotFound => NotFound(),
            HardDeleteIllustrationResult.Active => Conflict(new { error = "Illustration must be moved to trash before it can be permanently deleted." }),
            HardDeleteIllustrationResult.Deleted => Ok(summary),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }

    [HttpPost("trash/permanent-delete")]
    public async Task<ActionResult<HardDeleteIllustrationSummaryDto>> BulkHardDeleteIllustrations(
        [FromBody] BulkHardDeleteRequest request,
        CancellationToken cancellationToken = default)
    {
        var summary = await _illustrationCommandService.BulkHardDeleteIllustrationsAsync(request, cancellationToken);
        return Ok(summary);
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

    [HttpPost("{id}/tags")]
    public async Task<IActionResult> AddTag(
        [FromRoute] Guid id,
        [FromBody] AddTagRequest request,
        CancellationToken cancellationToken = default)
    {
        var success = await _illustrationCommandService.AddTagAsync(id, request.TagId, cancellationToken);
        if (!success) return NotFound();
        return Ok();
    }

    [HttpDelete("{id}/tags/{tagId}")]
    public async Task<IActionResult> RemoveTag(
        [FromRoute] Guid id,
        [FromRoute] Guid tagId,
        CancellationToken cancellationToken = default)
    {
        await _illustrationCommandService.RemoveTagAsync(id, tagId, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id}/authors")]
    public async Task<IActionResult> AddAuthor(
        [FromRoute] Guid id,
        [FromBody] AddAuthorRequest request,
        CancellationToken cancellationToken = default)
    {
        var success = await _illustrationCommandService.AddAuthorAsync(id, request.AuthorId, cancellationToken);
        if (!success) return NotFound();
        return Ok();
    }

    [HttpDelete("{id}/authors/{authorId}")]
    public async Task<IActionResult> RemoveAuthor(
        [FromRoute] Guid id,
        [FromRoute] Guid authorId,
        CancellationToken cancellationToken = default)
    {
        await _illustrationCommandService.RemoveAuthorAsync(id, authorId, cancellationToken);
        return NoContent();
    }
}
