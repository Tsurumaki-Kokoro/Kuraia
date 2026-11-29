namespace Kuraia.Backend.Application.Tagging;

public sealed class AutoTaggerNodeStatusDto
{
    public string BaseUrl { get; set; } = string.Empty;
    public bool IsPrimary { get; set; }
    public bool IsReady { get; set; }
    public string? Reason { get; set; }
    public string? ModelVersion { get; set; }
    public string ExecutionProvider { get; set; } = string.Empty;
    public int? LatencyMs { get; set; }
}

public sealed class AutoTaggingStatusDto
{
    public bool Enabled { get; set; }
    public string ProviderName { get; set; } = string.Empty;
    public string ModelVersion { get; set; } = string.Empty;
    public bool IsReady { get; set; }
    public string? Reason { get; set; }
    public string? ModelPath { get; set; }
    public string ExecutionProvider { get; set; } = string.Empty;
    public int MaxTagsPerIllustration { get; set; }
    public Dictionary<string, float> CategoryThresholds { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public long ActiveIllustrations { get; set; }
    public long PendingAutoTagCount { get; set; }
    public long UntaggedCount { get; set; }

    public List<AutoTaggerNodeStatusDto> Nodes { get; set; } = new();

    public bool ExternalLlmEnabled { get; set; }
    public string ExternalLlmProtocol { get; set; } = "openai";
    public string? ExternalLlmBaseUrl { get; set; }
    public string? ExternalLlmModel { get; set; }
}

public sealed class RunAutoTaggingJobRequest
{
    public string? Provider { get; set; }
    public List<Guid>? IllustrationIds { get; set; }
    public bool ForceRetag { get; set; }
    public bool RetryFailed { get; set; } = false;
    public bool OnlyUntagged { get; set; }
    public int? MaxItems { get; set; }
    public int? MaxTagsPerIllustration { get; set; }
    public Dictionary<string, float>? CategoryThresholds { get; set; }
    public Guid? InitializationRunId { get; set; }
}

public sealed class AutoTaggingFileError
{
    public Guid IllustrationId { get; set; }
    public string FilePath { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
}

public sealed class AutoTaggingJobResultDto
{
    public string ProviderName { get; set; } = string.Empty;
    public string ModelVersion { get; set; } = string.Empty;
    public int TotalCandidates { get; set; }
    public int ProcessedIllustrations { get; set; }
    public int TaggedIllustrations { get; set; }
    public int SkippedIllustrations { get; set; }
    public int FailedIllustrations { get; set; }
    public int NewTagsCreated { get; set; }
    public int TagLinksAdded { get; set; }
    public int TagLinksUpdated { get; set; }
    public List<AutoTaggingFileError> Errors { get; set; } = new();
}
