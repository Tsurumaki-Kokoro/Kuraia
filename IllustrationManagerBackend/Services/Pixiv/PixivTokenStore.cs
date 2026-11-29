using System.Collections.Concurrent;
using System.Text.Json;
using IllustrationManagerBackend.Configuration;
using Microsoft.Extensions.Options;
using PixivApi;

namespace IllustrationManagerBackend.Services.Pixiv;

public sealed class PixivTokenStore : IPixivTokenStore, IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private static readonly TimeSpan PkceTtl = TimeSpan.FromMinutes(15);

    private readonly PixivOptions _pixivOptions;
    private readonly StorageOptions _storageOptions;
    private readonly PixivAuthClient _authClient;
    private readonly ILogger<PixivTokenStore> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly ConcurrentDictionary<string, PendingPkceSession> _pkceSessions = new();

    private string? _cachedAccessToken;
    private DateTimeOffset _accessTokenExpiresAt = DateTimeOffset.MinValue;
    private StoredTokenPayload? _storedPayload;
    private bool _storedPayloadLoaded;

    public PixivTokenStore(
        IOptions<PixivOptions> pixivOptions,
        IOptions<StorageOptions> storageOptions,
        PixivAuthClient authClient,
        ILogger<PixivTokenStore> logger)
    {
        _pixivOptions = pixivOptions.Value;
        _storageOptions = storageOptions.Value;
        _authClient = authClient;
        _logger = logger;
    }

    public PixivOAuthStartResult StartOAuthSession()
    {
        PruneExpiredPkceSessions();
        var started = _authClient.StartOAuthPkce();
        _pkceSessions[started.State] = new PendingPkceSession(started.CodeVerifier, DateTimeOffset.UtcNow.Add(PkceTtl));
        return started;
    }

    public string? ConsumePkceVerifier(string state)
    {
        PruneExpiredPkceSessions();
        if (string.IsNullOrWhiteSpace(state))
        {
            return null;
        }

        if (_pkceSessions.TryRemove(state.Trim(), out var session) && session.ExpiresAt > DateTimeOffset.UtcNow)
        {
            return session.CodeVerifier;
        }

        return null;
    }

    public async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var now = DateTimeOffset.UtcNow;
            if (!string.IsNullOrWhiteSpace(_cachedAccessToken) && _accessTokenExpiresAt > now.AddMinutes(5))
            {
                return _cachedAccessToken;
            }

            await EnsureStoredPayloadLoadedAsync(cancellationToken);
            var (refreshToken, source) = ResolveActiveRefreshToken();
            if (string.IsNullOrWhiteSpace(refreshToken))
            {
                throw new InvalidOperationException("Pixiv refresh token is not configured.");
            }

            var tokenResponse = await _authClient.RefreshAccessTokenAsync(
                refreshToken,
                _pixivOptions.ToClientOptions(),
                cancellationToken);

            _cachedAccessToken = tokenResponse.AccessToken;
            var expiresIn = tokenResponse.ExpiresIn > 60 ? tokenResponse.ExpiresIn : 3600;
            _accessTokenExpiresAt = DateTimeOffset.UtcNow.AddSeconds(expiresIn);

            var rotatedRefresh = !string.IsNullOrWhiteSpace(tokenResponse.RefreshToken)
                ? tokenResponse.RefreshToken.Trim()
                : refreshToken;

            if (source == "store" && (
                !string.Equals(rotatedRefresh, _storedPayload?.RefreshToken, StringComparison.Ordinal) ||
                !string.IsNullOrWhiteSpace(tokenResponse.User?.Id)))
            {
                await PersistPayloadLockedAsync(
                    new StoredTokenPayload(
                        rotatedRefresh,
                        tokenResponse.User?.Id ?? _storedPayload?.UserId,
                        tokenResponse.User?.Name ?? _storedPayload?.UserName,
                        DateTimeOffset.UtcNow),
                    cancellationToken);
            }

            return _cachedAccessToken;
        }
        finally
        {
            _gate.Release();
        }
    }

    public void InvalidateAccessToken()
    {
        _cachedAccessToken = null;
        _accessTokenExpiresAt = DateTimeOffset.MinValue;
    }

    public async Task SaveRefreshTokenAsync(
        string refreshToken,
        string? userId,
        string? userName,
        string? accessToken = null,
        int expiresInSeconds = 3600,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            throw new ArgumentException("Refresh token cannot be empty.", nameof(refreshToken));
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var payload = new StoredTokenPayload(
                refreshToken.Trim(),
                userId,
                userName,
                DateTimeOffset.UtcNow);

            await PersistPayloadLockedAsync(payload, cancellationToken);

            if (!string.IsNullOrWhiteSpace(accessToken))
            {
                _cachedAccessToken = accessToken;
                _accessTokenExpiresAt = DateTimeOffset.UtcNow.AddSeconds(Math.Max(60, expiresInSeconds));
            }
            else
            {
                InvalidateAccessToken();
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task ClearStoredTokenAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            _storedPayload = null;
            _storedPayloadLoaded = true;
            InvalidateAccessToken();

            var storePath = ResolveStorePath();
            if (!string.IsNullOrWhiteSpace(storePath) && File.Exists(storePath))
            {
                File.Delete(storePath);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<PixivTokenAuthInfo> GetAuthInfoAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await EnsureStoredPayloadLoadedAsync(cancellationToken);
            var (token, source) = ResolveActiveRefreshToken();
            if (string.IsNullOrWhiteSpace(token))
            {
                return new PixivTokenAuthInfo(false, "none", null, null, null);
            }

            return source == "store"
                ? new PixivTokenAuthInfo(true, "store", _storedPayload?.UserId, _storedPayload?.UserName, _storedPayload?.UpdatedAt)
                : new PixivTokenAuthInfo(true, "config", null, null, null);
        }
        finally
        {
            _gate.Release();
        }
    }

    private (string? Token, string Source) ResolveActiveRefreshToken()
    {
        if (!string.IsNullOrWhiteSpace(_storedPayload?.RefreshToken))
        {
            return (_storedPayload.RefreshToken.Trim(), "store");
        }

        if (!string.IsNullOrWhiteSpace(_pixivOptions.RefreshToken))
        {
            return (_pixivOptions.RefreshToken.Trim(), "config");
        }

        return (null, "none");
    }

    private async Task EnsureStoredPayloadLoadedAsync(CancellationToken cancellationToken)
    {
        if (_storedPayloadLoaded)
        {
            return;
        }

        _storedPayloadLoaded = true;
        var storePath = ResolveStorePath();
        if (string.IsNullOrWhiteSpace(storePath) || !File.Exists(storePath))
        {
            return;
        }

        try
        {
            var json = await File.ReadAllTextAsync(storePath, cancellationToken);
            _storedPayload = JsonSerializer.Deserialize<StoredTokenPayload>(json, JsonOptions);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to read Pixiv token store file at {Path}.", storePath);
            _storedPayload = null;
        }
    }

    private async Task PersistPayloadLockedAsync(StoredTokenPayload payload, CancellationToken cancellationToken)
    {
        var storePath = ResolveStorePath();
        if (string.IsNullOrWhiteSpace(storePath))
        {
            throw new InvalidOperationException("Cannot determine Pixiv token store path because Storage:DataRoot is not configured.");
        }

        var dir = Path.GetDirectoryName(storePath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var tempPath = $"{storePath}.{Guid.NewGuid():N}.tmp";
        var json = JsonSerializer.Serialize(payload, JsonOptions);
        await File.WriteAllTextAsync(tempPath, json, cancellationToken);
        File.Move(tempPath, storePath, overwrite: true);

        if (!OperatingSystem.IsWindows())
        {
            try
            {
                File.SetUnixFileMode(storePath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }
            catch
            {
                // Best-effort permission hardening
            }
        }

        _storedPayload = payload;
        _storedPayloadLoaded = true;
    }

    private string? ResolveStorePath()
    {
        if (!string.IsNullOrWhiteSpace(_pixivOptions.TokenStorePath))
        {
            return Path.GetFullPath(_pixivOptions.TokenStorePath.Trim());
        }

        var dataRoot = _storageOptions.ResolveDataRoot();
        if (!string.IsNullOrWhiteSpace(dataRoot))
        {
            return Path.Combine(dataRoot, "secrets", "pixiv-token.json");
        }

        return null;
    }

    private void PruneExpiredPkceSessions()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var pair in _pkceSessions)
        {
            if (pair.Value.ExpiresAt <= now)
            {
                _pkceSessions.TryRemove(pair.Key, out _);
            }
        }
    }

    public void Dispose()
    {
        _gate.Dispose();
    }

    private sealed record PendingPkceSession(string CodeVerifier, DateTimeOffset ExpiresAt);
    private sealed record StoredTokenPayload(string RefreshToken, string? UserId, string? UserName, DateTimeOffset UpdatedAt);
}
