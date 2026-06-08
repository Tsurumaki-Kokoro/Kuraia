using IllustrationManagerBackend.Application.Authors;
using IllustrationManagerBackend.Services.Authors;
using Microsoft.AspNetCore.Mvc;

namespace IllustrationManagerBackend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthorsController : ControllerBase
{
    private readonly IAuthorService _authorService;

    public AuthorsController(IAuthorService authorService)
    {
        _authorService = authorService;
    }

    [HttpGet]
    public async Task<ActionResult> GetAuthors(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken cancellationToken = default)
    {
        var query = new AuthorQueryParameters
        {
            Page = page,
            PageSize = pageSize,
            Search = search,
            SortBy = sortBy,
            SortDirection = sortDirection
        };

        var result = await _authorService.GetAuthorsAsync(query, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<AuthorDetailDto>> GetAuthorById(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
    {
        var author = await _authorService.GetAuthorByIdAsync(id, cancellationToken);
        if (author is null) return NotFound();
        return Ok(author);
    }

    [HttpPost]
    public async Task<ActionResult<AuthorDetailDto>> CreateAuthor(
        [FromBody] CreateAuthorRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var author = await _authorService.CreateAuthorAsync(request, cancellationToken);
            return CreatedAtAction(nameof(GetAuthorById), new { id = author.Id }, author);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<AuthorDetailDto>> UpdateAuthor(
        [FromRoute] Guid id,
        [FromBody] UpdateAuthorRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var author = await _authorService.UpdateAuthorAsync(id, request, cancellationToken);
            if (author is null) return NotFound();
            return Ok(author);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteAuthor(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
    {
        var success = await _authorService.DeleteAuthorAsync(id, cancellationToken);
        if (!success) return NotFound();
        return NoContent();
    }
}
