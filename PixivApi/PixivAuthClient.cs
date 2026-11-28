using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace PixivApi;

internal static class PixivHttpClientFactory
{
    public static HttpClient Create(PixivClientOptions options)
    {
        var handler = new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5)
        };

        if (!string.IsNullOrWhiteSpace(options.ProxyUrl))
        {
            handler.Proxy = new WebProxy(options.ProxyUrl.Trim());
            handler.UseProxy = true;
        }

        return new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(Math.Clamp(options.TimeoutSeconds, 5, 120))
        };
    }
}

internal static class PixivRequestSigner
{
    public static void ApplyHeaders(HttpRequestMessage request, PixivClientOptions options)
    {
        var clientTime = DateTimeOffset.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss+00:00", CultureInfo.InvariantCulture);
        var hashInput = Encoding.UTF8.GetBytes(clientTime + options.HashSecret);
        var clientHash = Convert.ToHexString(MD5.HashData(hashInput)).ToLowerInvariant();

        request.Headers.TryAddWithoutValidation("X-Client-Time", clientTime);
        request.Headers.TryAddWithoutValidation("X-Client-Hash", clientHash);
        request.Headers.TryAddWithoutValidation("App-OS", options.AppOs);
        request.Headers.TryAddWithoutValidation("App-OS-Version", options.AppOsVersion);
        request.Headers.TryAddWithoutValidation("App-Version", options.AppVersion);
        request.Headers.TryAddWithoutValidation("User-Agent", options.UserAgent);
        if (!string.IsNullOrWhiteSpace(options.AcceptLanguage))
        {
            request.Headers.TryAddWithoutValidation("Accept-Language", options.AcceptLanguage);
        }
    }
}

/// <summary>
/// Handles Pixiv OAuth PKCE authorization and refresh-token renewal.
/// </summary>
public sealed class PixivAuthClient
{
    private const string LoginBaseUrl = "https://app-api.pixiv.net/web/v1/login";
    private const string TokenEndpoint = "https://oauth.secure.pixiv.net/auth/token";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public PixivOAuthStartResult StartOAuthPkce()
    {
        var verifierBytes = RandomNumberGenerator.GetBytes(32);
        var codeVerifier = Base64UrlEncode(verifierBytes);
        var challengeBytes = SHA256.HashData(Encoding.ASCII.GetBytes(codeVerifier));
        var codeChallenge = Base64UrlEncode(challengeBytes);
        var state = Base64UrlEncode(RandomNumberGenerator.GetBytes(16));

        var query = string.Join("&", new[]
        {
            $"code_challenge={Uri.EscapeDataString(codeChallenge)}",
            "code_challenge_method=S256",
            "client=pixiv-android",
        });

        return new PixivOAuthStartResult($"{LoginBaseUrl}?{query}", codeVerifier, state);
    }

    public async Task<PixivTokenResponse> ExchangeAuthorizationCodeAsync(
        string codeOrCallbackUrl,
        string codeVerifier,
        PixivClientOptions options,
        CancellationToken cancellationToken = default)
    {
        var code = ExtractAuthorizationCode(codeOrCallbackUrl);
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new ArgumentException("Authorization code or callback URL does not contain a valid 'code' parameter.", nameof(codeOrCallbackUrl));
        }

        using var http = PixivHttpClientFactory.Create(options);
        using var request = new HttpRequestMessage(HttpMethod.Post, TokenEndpoint);
        PixivRequestSigner.ApplyHeaders(request, options);

        request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = options.ClientId,
            ["client_secret"] = options.ClientSecret,
            ["code"] = code,
            ["code_verifier"] = codeVerifier,
            ["grant_type"] = "authorization_code",
            ["include_policy"] = "true",
            ["redirect_uri"] = options.RedirectUri,
        });

        using var response = await http.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"Pixiv OAuth code exchange failed ({(int)response.StatusCode}): {Truncate(body, 400)}");
        }

        var token = JsonSerializer.Deserialize<PixivTokenResponse>(body, JsonOptions);
        if (token == null || string.IsNullOrWhiteSpace(token.AccessToken) || string.IsNullOrWhiteSpace(token.RefreshToken))
        {
            throw new InvalidOperationException("Pixiv OAuth token response was missing access_token or refresh_token.");
        }

        return token;
    }

    public async Task<PixivTokenResponse> RefreshAccessTokenAsync(
        string refreshToken,
        PixivClientOptions options,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            throw new ArgumentException("Refresh token is required.", nameof(refreshToken));
        }

        using var http = PixivHttpClientFactory.Create(options);
        using var request = new HttpRequestMessage(HttpMethod.Post, TokenEndpoint);
        PixivRequestSigner.ApplyHeaders(request, options);

        request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = options.ClientId,
            ["client_secret"] = options.ClientSecret,
            ["grant_type"] = "refresh_token",
            ["include_policy"] = "true",
            ["refresh_token"] = refreshToken.Trim(),
        });

        using var response = await http.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"Pixiv token refresh failed ({(int)response.StatusCode}): {Truncate(body, 400)}");
        }

        var token = JsonSerializer.Deserialize<PixivTokenResponse>(body, JsonOptions);
        if (token == null || string.IsNullOrWhiteSpace(token.AccessToken))
        {
            throw new InvalidOperationException("Pixiv token refresh response did not contain an access_token.");
        }

        return token;
    }

    public static string ExtractAuthorizationCode(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        var trimmed = input.Trim();
        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.Query))
        {
            var query = uri.Query.TrimStart('?');
            foreach (var part in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var idx = part.IndexOf('=');
                if (idx <= 0) continue;
                var key = Uri.UnescapeDataString(part[..idx]);
                if (string.Equals(key, "code", StringComparison.OrdinalIgnoreCase))
                {
                    return Uri.UnescapeDataString(part[(idx + 1)..]).Trim();
                }
            }
        }

        const string marker = "code=";
        var markerIndex = trimmed.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (markerIndex >= 0)
        {
            var rest = trimmed[(markerIndex + marker.Length)..];
            var ampIndex = rest.IndexOf('&');
            return (ampIndex >= 0 ? rest[..ampIndex] : rest).Trim();
        }

        return trimmed;
    }

    private static string Base64UrlEncode(byte[] bytes)
    {
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static string Truncate(string text, int maxLength)
    {
        return text.Length <= maxLength ? text : text[..maxLength] + "...";
    }
}
