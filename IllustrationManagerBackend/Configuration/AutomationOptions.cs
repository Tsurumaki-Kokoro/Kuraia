namespace IllustrationManagerBackend.Configuration;

public sealed class AutomationOptions
{
    public const string SectionName = "Automation";

    public bool AutoImportEnabled { get; set; } = false;
    public int ImportIntervalMinutes { get; set; } = 30;
    public int InitialDelaySeconds { get; set; } = 30;
}
