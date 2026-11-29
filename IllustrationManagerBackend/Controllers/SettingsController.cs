using System.Text.RegularExpressions;
using IllustrationManagerBackend.Application.Settings;
using IllustrationManagerBackend.Services.Paths;
using IllustrationManagerBackend.Services.Settings;
using Microsoft.AspNetCore.Mvc;
using PixivApi;

namespace IllustrationManagerBackend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SettingsController : ControllerBase
{
    private readonly IRuntimeSettingsService _runtimeSettingsService;
    private readonly IStoragePathResolver _storagePathResolver;

    public SettingsController(
        IRuntimeSettingsService runtimeSettingsService,
        IStoragePathResolver storagePathResolver)
    {
        _runtimeSettingsService = runtimeSettingsService;
        _storagePathResolver = storagePathResolver;
    }

    [HttpGet]
    public async Task<ActionResult<RuntimeSettingsDto>> GetSettings(CancellationToken cancellationToken = default)
    {
        var dto = await _runtimeSettingsService.GetSettingsDtoAsync(cancellationToken);
        return Ok(dto);
    }

    [HttpPut]
    public async Task<ActionResult<RuntimeSettingsDto>> UpdateSettings(
        [FromBody] UpdateRuntimeSettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        var dto = await _runtimeSettingsService.UpdateAsync(request, cancellationToken);
        if (request.StorageRoots != null)
        {
            await _storagePathResolver.ReloadManagedRootsAsync(cancellationToken);
            dto = await _runtimeSettingsService.GetSettingsDtoAsync(cancellationToken);
        }
        return Ok(dto);
    }

    [HttpPost("reset")]
    public async Task<ActionResult<RuntimeSettingsDto>> ResetSettings(
        [FromBody] ResetRuntimeSettingsRequest? request,
        CancellationToken cancellationToken = default)
    {
        var section = request?.Section ?? "all";
        var dto = await _runtimeSettingsService.ResetAsync(section, cancellationToken);
        if (section.Trim().ToLowerInvariant() is "storage-roots" or "all")
        {
            await _storagePathResolver.ReloadManagedRootsAsync(cancellationToken);
            dto = await _runtimeSettingsService.GetSettingsDtoAsync(cancellationToken);
        }
        return Ok(dto);
    }

    [HttpPost("pixiv/test-pattern")]
    public ActionResult<TestPixivPatternResultDto> TestPixivPattern([FromBody] TestPixivPatternRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.SampleFilePath))
        {
            return BadRequest(new { error = "SampleFilePath is required." });
        }

        var patterns = request.CustomPatterns ?? _runtimeSettingsService.GetEffectivePixiv().CustomFilenamePatterns;

        foreach (var pattern in patterns)
        {
            if (string.IsNullOrWhiteSpace(pattern)) continue;
            try
            {
                _ = new Regex(pattern, RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(200));
            }
            catch (ArgumentException ex)
            {
                return Ok(new TestPixivPatternResultDto
                {
                    Matched = false,
                    Error = $"Invalid regex '{pattern}': {ex.Message}"
                });
            }
        }

        var parsed = PixivFilenameParser.ParseFromPath(request.SampleFilePath, patterns);
        return Ok(new TestPixivPatternResultDto
        {
            Matched = parsed != null,
            Pid = parsed?.Pid,
            PageIndex = parsed?.PageIndex,
            MatchedRule = parsed?.MatchedRule
        });
    }
}
