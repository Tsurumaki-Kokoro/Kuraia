using System.Text.Json;
using IllustrationManagerBackend.Application.Jobs;
using IllustrationManagerBackend.Application.Pixiv;
using IllustrationManagerBackend.Configuration;
using IllustrationManagerBackend.Services.Jobs;
using IllustrationManagerBackend.Services.Pixiv;
using IllustrationManagerBackend.Services.Settings;
using Microsoft.AspNetCore.Mvc;
using PixivApi;

namespace IllustrationManagerBackend.Controllers;

[ApiController]
[Route("api/pixiv")]
public class PixivController : ControllerBase
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IPixivSyncService _pixivSyncService;
    private readonly IPixivTokenStore _tokenStore;
    private readonly PixivAuthClient _authClient;
    private readonly IBackgroundJobService _jobService;
    private readonly IRuntimeSettingsService _runtimeSettings;

    public PixivController(
        IPixivSyncService pixivSyncService,
        IPixivTokenStore tokenStore,
        PixivAuthClient authClient,
        IBackgroundJobService jobService,
        IRuntimeSettingsService runtimeSettings)
    {
        _pixivSyncService = pixivSyncService;
        _tokenStore = tokenStore;
        _authClient = authClient;
        _jobService = jobService;
        _runtimeSettings = runtimeSettings;
    }

    private PixivOptions _options => _runtimeSettings.GetEffectivePixiv();

    [HttpGet("status")]
    public async Task<ActionResult<PixivStatusDto>> GetStatus(CancellationToken cancellationToken = default)
    {
        var status = await _pixivSyncService.GetStatusAsync(cancellationToken);
        return Ok(status);
    }

    [HttpPost("auth/start")]
    public ActionResult<PixivOAuthStartResponseDto> StartOAuth()
    {
        var started = _tokenStore.StartOAuthSession();
        return Ok(new PixivOAuthStartResponseDto
        {
            LoginUrl = started.LoginUrl,
            State = started.State
        });
    }

    [HttpPost("auth/exchange")]
    public async Task<ActionResult<PixivAuthResultDto>> ExchangeOAuthCode(
        [FromBody] PixivOAuthExchangeRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.State) || string.IsNullOrWhiteSpace(request.CodeOrCallbackUrl))
        {
            return BadRequest(new { error = "Both state and codeOrCallbackUrl are required." });
        }

        var verifier = _tokenStore.ConsumePkceVerifier(request.State);
        if (string.IsNullOrWhiteSpace(verifier))
        {
            return BadRequest(new { error = "OAuth session expired or invalid. Please generate a new login link." });
        }

        try
        {
            var token = await _authClient.ExchangeAuthorizationCodeAsync(
                request.CodeOrCallbackUrl,
                verifier,
                _options.ToClientOptions(),
                cancellationToken);

            await _tokenStore.SaveRefreshTokenAsync(
                token.RefreshToken,
                token.User?.Id,
                token.User?.Name,
                token.AccessToken,
                token.ExpiresIn,
                cancellationToken);

            return Ok(new PixivAuthResultDto
            {
                Success = true,
                RefreshToken = token.RefreshToken,
                UserId = token.User?.Id,
                UserName = token.User?.Name,
                PersistedToStore = true,
                Message = "Pixiv account authorized and refresh token saved."
            });
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("auth/token")]
    public async Task<ActionResult<PixivAuthResultDto>> SaveRefreshToken(
        [FromBody] PixivSaveTokenRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return BadRequest(new { error = "RefreshToken is required." });
        }

        try
        {
            var token = await _authClient.RefreshAccessTokenAsync(
                request.RefreshToken,
                _options.ToClientOptions(),
                cancellationToken);

            var activeRefresh = !string.IsNullOrWhiteSpace(token.RefreshToken)
                ? token.RefreshToken
                : request.RefreshToken.Trim();

            await _tokenStore.SaveRefreshTokenAsync(
                activeRefresh,
                token.User?.Id,
                token.User?.Name,
                token.AccessToken,
                token.ExpiresIn,
                cancellationToken);

            return Ok(new PixivAuthResultDto
            {
                Success = true,
                RefreshToken = activeRefresh,
                UserId = token.User?.Id,
                UserName = token.User?.Name,
                PersistedToStore = true,
                Message = "Pixiv refresh token verified and saved."
            });
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpDelete("auth/token")]
    public async Task<IActionResult> ClearStoredToken(CancellationToken cancellationToken = default)
    {
        await _tokenStore.ClearStoredTokenAsync(cancellationToken);
        return NoContent();
    }

    [HttpPost("jobs")]
    public async Task<IActionResult> EnqueueSyncJob(
        [FromBody] RunPixivSyncJobRequest? request,
        CancellationToken cancellationToken = default)
    {
        if (request?.IllustrationIds is not { Count: > 0 })
        {
            return Conflict(new
            {
                error = "Full-library Pixiv sync is managed by the Initialization pipeline. Use /api/initialization/runs or provide illustrationIds for targeted sync."
            });
        }

        var status = await _pixivSyncService.GetStatusAsync(cancellationToken);
        if (!status.Enabled || !status.IsConfigured)
        {
            return BadRequest(new { error = "Pixiv synchronization is not configured. Please authorize or provide a refresh token first." });
        }

        try
        {
            var payloadJson = JsonSerializer.Serialize(request, JsonOptions);
            var job = await _jobService.EnqueueAsync(BackgroundJobTypes.PixivSync, payloadJson, cancellationToken);
            return Accepted($"/api/jobs/{job.Id}", job);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
    }

    [HttpPost("illustrations/{id:guid}/bind")]
    public async Task<ActionResult<BindPixivResultDto>> BindIllustration(
        [FromRoute] Guid id,
        [FromBody] BindPixivRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _pixivSyncService.BindAndOptionallySyncAsync(id, request, cancellationToken);
            if (result == null)
            {
                return NotFound();
            }
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }
}
