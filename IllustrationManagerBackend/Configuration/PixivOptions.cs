using PixivApi;

namespace IllustrationManagerBackend.Configuration;

public sealed class PixivOptions
{
    public const string SectionName = "Pixiv";

    public bool Enabled { get; set; } = true;
    public string? RefreshToken { get; set; }
    public string? TokenStorePath { get; set; }
    public string? ProxyUrl { get; set; }
    public string AcceptLanguage { get; set; } = "zh-cn";

    public int MinDelayMs { get; set; } = 1500;
    public int MaxDelayMs { get; set; } = 3000;
    public int MaxRetriesOnRateLimit { get; set; } = 3;
    public int MaxConsecutiveFailures { get; set; } = 5;

    public bool DownloadAuthorAvatars { get; set; } = true;
    public bool SyncTags { get; set; } = true;
    public List<string> CustomFilenamePatterns { get; set; } = new();

    public PixivClientOptions ToClientOptions() => new()
    {
        ProxyUrl = string.IsNullOrWhiteSpace(ProxyUrl) ? null : ProxyUrl.Trim(),
        AcceptLanguage = string.IsNullOrWhiteSpace(AcceptLanguage) ? "zh-cn" : AcceptLanguage.Trim(),
    };
}
