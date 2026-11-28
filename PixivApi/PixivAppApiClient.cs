using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace PixivApi;

/// <summary>
/// Lightweight client for Pixiv App API v1 illustration detail and pximg asset downloads.
/// </summary>
public sealed class PixivAppApiClient
{
    private const string IllustDetailUrl = "https://app-api.pixiv.net/v1/illust/detail";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly string[] DeletedKeywords =
    [
        "削除",
        "存在しない",
        "見つかりませんでした",
        "not exist",
        "deleted",
        "not found",
        "has been deleted",
        "doesn't exist"
    ];

    public async Task<PixivIllustFetchResult> GetIllustDetailAsync(
        string pid,
        string accessToken,
        PixivClientOptions options,
        CancellationToken cancellationToken = default)
    {
        using var http = PixivHttpClientFactory.Create(options);
        var url = $"{IllustDetailUrl}?illust_id={Uri.EscapeDataString(pid)}";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        PixivRequestSigner.ApplyHeaders(request, options);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                TimeSpan? retryAfter = response.Headers.RetryAfter?.Delta;
                if (retryAfter is null && response.Headers.RetryAfter?.Date is { } retryDate)
                {
                    var delta = retryDate - DateTimeOffset.UtcNow;
                    if (delta > TimeSpan.Zero)
                    {
                        retryAfter = delta;
                    }
                }

                return new PixivIllustFetchResult(
                    PixivApiResultKind.RateLimited,
                    ErrorMessage: "Pixiv API rate limited (HTTP 429).",
                    RetryAfter: retryAfter);
            }

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                return new PixivIllustFetchResult(
                    PixivApiResultKind.AuthFailed,
                    ErrorMessage: $"Pixiv API authentication failed (HTTP {(int)response.StatusCode}).");
            }

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return new PixivIllustFetchResult(
                    PixivApiResultKind.NotFoundOrDeleted,
                    ErrorMessage: "Artwork not found on Pixiv (HTTP 404).");
            }

            if ((int)response.StatusCode >= 500)
            {
                return new PixivIllustFetchResult(
                    PixivApiResultKind.TransientError,
                    ErrorMessage: $"Pixiv upstream error (HTTP {(int)response.StatusCode}).");
            }

            PixivIllustDetailResponse? parsed;
            try
            {
                parsed = JsonSerializer.Deserialize<PixivIllustDetailResponse>(body, JsonOptions);
            }
            catch (JsonException ex)
            {
                return new PixivIllustFetchResult(
                    PixivApiResultKind.TransientError,
                    ErrorMessage: $"Failed to parse Pixiv response JSON: {ex.Message}");
            }

            var errorText = parsed?.Error?.UserMessage ?? parsed?.Error?.Message ?? parsed?.Error?.Reason;
            if (!string.IsNullOrWhiteSpace(errorText))
            {
                if (DeletedKeywords.Any(k => errorText.Contains(k, StringComparison.OrdinalIgnoreCase)))
                {
                    return new PixivIllustFetchResult(
                        PixivApiResultKind.NotFoundOrDeleted,
                        ErrorMessage: errorText);
                }

                return new PixivIllustFetchResult(
                    response.StatusCode == HttpStatusCode.BadRequest ? PixivApiResultKind.NotFoundOrDeleted : PixivApiResultKind.TransientError,
                    ErrorMessage: errorText);
            }

            if (!response.IsSuccessStatusCode || parsed?.Illust is null || parsed.Illust.Id <= 0)
            {
                return new PixivIllustFetchResult(
                    PixivApiResultKind.NotFoundOrDeleted,
                    ErrorMessage: "Artwork was not returned by Pixiv.");
            }

            var illust = parsed.Illust;
            if (!illust.Visible && string.IsNullOrWhiteSpace(illust.Title) && illust.User is null)
            {
                return new PixivIllustFetchResult(
                    PixivApiResultKind.Restricted,
                    ErrorMessage: "Artwork is hidden or restricted by account settings.");
            }

            string? rawIllustJson = null;
            using (var doc = JsonDocument.Parse(body))
            {
                if (doc.RootElement.TryGetProperty("illust", out var illustElement))
                {
                    rawIllustJson = illustElement.GetRawText();
                }
            }

            return new PixivIllustFetchResult(
                PixivApiResultKind.Success,
                Illust: illust,
                RawIllustJson: rawIllustJson);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new PixivIllustFetchResult(
                PixivApiResultKind.TransientError,
                ErrorMessage: ex.Message);
        }
    }

    public async Task<(byte[] Bytes, string? ContentType)> DownloadImageBytesAsync(
        string imageUrl,
        PixivClientOptions options,
        long maxBytes = 5 * 1024 * 1024,
        CancellationToken cancellationToken = default)
    {
        using var http = PixivHttpClientFactory.Create(options);
        using var request = new HttpRequestMessage(HttpMethod.Get, imageUrl);
        request.Headers.TryAddWithoutValidation("Referer", "https://app-api.pixiv.net/");
        request.Headers.TryAddWithoutValidation("User-Agent", options.UserAgent);

        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"Failed to download image ({(int)response.StatusCode}).");
        }

        if (response.Content.Headers.ContentLength > maxBytes)
        {
            throw new InvalidOperationException($"Image exceeds max allowed size ({maxBytes} bytes).");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var ms = new MemoryStream();
        var buffer = new byte[16 * 1024];
        long totalRead = 0;
        int read;
        while ((read = await stream.ReadAsync(buffer, cancellationToken)) > 0)
        {
            totalRead += read;
            if (totalRead > maxBytes)
            {
                throw new InvalidOperationException($"Image exceeds max allowed size ({maxBytes} bytes).");
            }
            ms.Write(buffer, 0, read);
        }

        return (ms.ToArray(), response.Content.Headers.ContentType?.MediaType);
    }
}
