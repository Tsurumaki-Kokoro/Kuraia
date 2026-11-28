using PixivApi;

namespace IllustrationManagerBackend.Services.Pixiv;

public sealed record PixivTokenAuthInfo(
    bool HasRefreshToken,
    string TokenSource,
    string? UserId,
    string? UserName,
    DateTimeOffset? UpdatedAt);

public interface IPixivTokenStore
{
    PixivOAuthStartResult StartOAuthSession();
    string? ConsumePkceVerifier(string state);

    Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default);
    void InvalidateAccessToken();

    Task SaveRefreshTokenAsync(
        string refreshToken,
        string? userId,
        string? userName,
        string? accessToken = null,
        int expiresInSeconds = 3600,
        CancellationToken cancellationToken = default);

    Task ClearStoredTokenAsync(CancellationToken cancellationToken = default);
    Task<PixivTokenAuthInfo> GetAuthInfoAsync(CancellationToken cancellationToken = default);
}
