namespace Kuraia.Backend.Application.Settings;

public class RuntimeSettingsDto
{
    public AutomationSettingsDto Automation { get; set; } = new();
    public List<StorageRootAutomationSettingDto> StorageRoots { get; set; } = new();
    public AutoTaggingSettingsDto AutoTagging { get; set; } = new();
    public PixivSettingsDto Pixiv { get; set; } = new();
    public SystemDiagnosticsDto System { get; set; } = new();
}

public class AutomationSettingsDto
{
    public bool AutoImportEnabled { get; set; }
    public int ImportIntervalMinutes { get; set; } = 30;
    public int InitialDelaySeconds { get; set; } = 30;
}

public class StorageRootAutomationSettingDto
{
    public string Name { get; set; } = string.Empty;
    public string RootDirectory { get; set; } = string.Empty;
    public bool IsOnline { get; set; }
    public bool IsReadOnly { get; set; }
    public bool AutoTagOnImport { get; set; }
    public bool AutoPixivSyncOnImport { get; set; }
}

public class UpdateStorageRootPolicyItem
{
    public string Name { get; set; } = string.Empty;
    public bool AutoTagOnImport { get; set; }
    public bool AutoPixivSyncOnImport { get; set; }
}

public class AutoTaggingSettingsDto
{
    public bool Enabled { get; set; } = true;
    public string DefaultProvider { get; set; } = "pixai-onnx";
    public int MaxTagsPerIllustration { get; set; } = 60;
    public bool UnloadAfterJob { get; set; } = true;
    public Dictionary<string, float> CategoryThresholds { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public HttpTaggerSettingsDto HttpTagger { get; set; } = new();
    public ExternalLlmSettingsDto ExternalLlm { get; set; } = new();
}

public class HttpTaggerSettingsDto
{
    public string BaseUrl { get; set; } = "http://localhost:8000";
    public List<string> AdditionalEndpoints { get; set; } = new();
    public int TimeoutSeconds { get; set; } = 120;
    public int ConcurrencyPerNode { get; set; } = 2;
    public int BatchSize { get; set; } = 4;
    public bool PreResizeBeforeUpload { get; set; } = true;
    public int PreResizeMaxEdge { get; set; } = 1008;
}

public class ExternalLlmSettingsDto
{
    public bool Enabled { get; set; }
    public string Protocol { get; set; } = "openai";
    public string BaseUrl { get; set; } = "http://localhost:11434";
    public string Model { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 120;
}

public class PixivSettingsDto
{
    public bool Enabled { get; set; } = true;
    public string? ProxyUrl { get; set; }
    public string AcceptLanguage { get; set; } = "zh-cn";
    public int MinDelayMs { get; set; } = 1500;
    public int MaxDelayMs { get; set; } = 3000;
    public int MaxRetriesOnRateLimit { get; set; } = 3;
    public int MaxConsecutiveFailures { get; set; } = 5;
    public bool DownloadAuthorAvatars { get; set; } = true;
    public bool SyncTags { get; set; } = true;
    public List<string> CustomFilenamePatterns { get; set; } = new();
}

public class SystemDiagnosticsDto
{
    public string AppVersion { get; set; } = "1.0.0";
    public string DotNetVersion { get; set; } = string.Empty;
    public string OsDescription { get; set; } = string.Empty;
    public string EnvironmentName { get; set; } = string.Empty;
    public string MediaRoot { get; set; } = string.Empty;
    public string DataRoot { get; set; } = string.Empty;
    public string ThumbnailRoot { get; set; } = string.Empty;
    public string GlossaryDirectory { get; set; } = string.Empty;
    public string AutoTaggingProvider { get; set; } = string.Empty;
    public bool AutoTaggingReady { get; set; }
    public string AutoTaggingModelVersion { get; set; } = string.Empty;
    public string AutoTaggingExecutionProvider { get; set; } = string.Empty;
    public long ActiveIllustrations { get; set; }
    public long TotalTags { get; set; }
    public long TotalAuthors { get; set; }
    public long TotalFiles { get; set; }
    public int ActiveJobCount { get; set; }
}

public class UpdateRuntimeSettingsRequest
{
    public AutomationSettingsDto? Automation { get; set; }
    public List<UpdateStorageRootPolicyItem>? StorageRoots { get; set; }
    public AutoTaggingSettingsDto? AutoTagging { get; set; }
    public PixivSettingsDto? Pixiv { get; set; }
}

public class ResetRuntimeSettingsRequest
{
    public string Section { get; set; } = "all";
}

public class TestPixivPatternRequest
{
    public string SampleFilePath { get; set; } = string.Empty;
    public List<string>? CustomPatterns { get; set; }
}

public class TestPixivPatternResultDto
{
    public bool Matched { get; set; }
    public string? Pid { get; set; }
    public int? PageIndex { get; set; }
    public string? MatchedRule { get; set; }
    public string? Error { get; set; }
}
