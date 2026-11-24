using IllustrationManagerBackend.Application.Duplicates;
using IllustrationManagerBackend.Services.Duplicates;
using Microsoft.AspNetCore.Mvc;

namespace IllustrationManagerBackend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DuplicatesController : ControllerBase
{
    private readonly IDuplicateService _duplicateService;

    public DuplicatesController(IDuplicateService duplicateService)
    {
        _duplicateService = duplicateService;
    }

    [HttpGet]
    public async Task<ActionResult<List<DuplicateGroupDto>>> GetDuplicates(CancellationToken cancellationToken = default)
    {
        var groups = await _duplicateService.GetDuplicateGroupsAsync(cancellationToken);
        return Ok(groups);
    }

    [HttpPost("resolve")]
    public async Task<ActionResult<ResolveDuplicatesResultDto>> ResolveDuplicates(
        [FromBody] ResolveDuplicatesRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _duplicateService.ResolveDuplicatesAsync(request, cancellationToken);
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }
}
