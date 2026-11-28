namespace PixivApi;

/// <summary>
/// Configuration for Pixiv App API and OAuth PKCE clients.
/// </summary>
public sealed class PixivClientOptions
{
    public string ClientId { get; set; } = "MOBrBDS8blbauoSck0ZfDbtuzpyT";
    public string ClientSecret { get; set; } = "lsACyCD94FhDUtGTXi3QzcFE2uU1hqtDaKeqrdwj";
    public string HashSecret { get; set; } = "28c1fdd170a5204386cb1313c7077b34f83e4aaf4aa829ce78c231e05b0bae2c";
    public string RedirectUri { get; set; } = "https://app-api.pixiv.net/web/v1/users/auth/pixiv/callback";

    public string AppOs { get; set; } = "ios";
    public string AppOsVersion { get; set; } = "14.6";
    public string AppVersion { get; set; } = "7.13.3";
    public string UserAgent { get; set; } = "PixivIOSApp/7.13.3 (iOS 14.6; iPhone13,2)";
    public string AcceptLanguage { get; set; } = "zh-cn";

    public string? ProxyUrl { get; set; }
    public int TimeoutSeconds { get; set; } = 30;
}
