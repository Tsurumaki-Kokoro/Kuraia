using System.Text.Json.Serialization;

namespace PixivApi;

public sealed record PixivOAuthStartResult(string LoginUrl, string CodeVerifier, string State);

public sealed class PixivTokenResponse
{
    [JsonPropertyName("access_token")]
    public string AccessToken { get; set; } = string.Empty;

    [JsonPropertyName("refresh_token")]
    public string RefreshToken { get; set; } = string.Empty;

    [JsonPropertyName("expires_in")]
    public int ExpiresIn { get; set; }

    [JsonPropertyName("user")]
    public PixivOAuthUser? User { get; set; }
}

public sealed class PixivOAuthUser
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("account")]
    public string? Account { get; set; }
}

public sealed class PixivIllustDetailResponse
{
    [JsonPropertyName("illust")]
    public PixivIllustDto? Illust { get; set; }

    [JsonPropertyName("error")]
    public PixivApiErrorBody? Error { get; set; }
}

public sealed class PixivApiErrorBody
{
    [JsonPropertyName("user_message")]
    public string? UserMessage { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }

    [JsonPropertyName("reason")]
    public string? Reason { get; set; }
}

public sealed class PixivIllustDto
{
    [JsonPropertyName("id")]
    public long Id { get; set; }

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("type")]
    public string Type { get; set; } = "illust";

    [JsonPropertyName("caption")]
    public string? Caption { get; set; }

    [JsonPropertyName("restrict")]
    public int Restrict { get; set; }

    [JsonPropertyName("x_restrict")]
    public int XRestrict { get; set; }

    [JsonPropertyName("sanity_level")]
    public int SanityLevel { get; set; }

    [JsonPropertyName("create_date")]
    public DateTimeOffset? CreateDate { get; set; }

    [JsonPropertyName("page_count")]
    public int PageCount { get; set; }

    [JsonPropertyName("width")]
    public int Width { get; set; }

    [JsonPropertyName("height")]
    public int Height { get; set; }

    [JsonPropertyName("visible")]
    public bool Visible { get; set; } = true;

    [JsonPropertyName("illust_ai_type")]
    public int IllustAiType { get; set; }

    [JsonPropertyName("total_view")]
    public long TotalView { get; set; }

    [JsonPropertyName("total_bookmarks")]
    public long TotalBookmarks { get; set; }

    [JsonPropertyName("user")]
    public PixivUserDto? User { get; set; }

    [JsonPropertyName("tags")]
    public List<PixivTagDto> Tags { get; set; } = new();

    [JsonPropertyName("tools")]
    public List<string> Tools { get; set; } = new();
}

public sealed class PixivUserDto
{
    [JsonPropertyName("id")]
    public long Id { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("account")]
    public string? Account { get; set; }

    [JsonPropertyName("profile_image_urls")]
    public PixivProfileImageUrlsDto? ProfileImageUrls { get; set; }
}

public sealed class PixivProfileImageUrlsDto
{
    [JsonPropertyName("medium")]
    public string? Medium { get; set; }
}

public sealed class PixivTagDto
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("translated_name")]
    public string? TranslatedName { get; set; }
}

public enum PixivApiResultKind
{
    Success,
    NotFoundOrDeleted,
    Restricted,
    RateLimited,
    AuthFailed,
    TransientError
}

public sealed record PixivIllustFetchResult(
    PixivApiResultKind Kind,
    PixivIllustDto? Illust = null,
    string? RawIllustJson = null,
    string? ErrorMessage = null,
    TimeSpan? RetryAfter = null);
