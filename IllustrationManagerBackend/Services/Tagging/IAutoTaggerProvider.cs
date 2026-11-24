namespace IllustrationManagerBackend.Services.Tagging;

public sealed record AutoTaggingInput(
    Guid IllustrationId,
    string PhysicalFilePath,
    float ConfidenceThreshold = 0.35f);

public sealed record PredictedTag(
    string Name,
    string? Category,
    float? Confidence);

public sealed record AutoTaggingOutput(
    IReadOnlyList<PredictedTag> Tags,
    string? Rating = null,
    string? Caption = null);

/// <summary>
/// 自动打标模型提供方统一抽象，同时兼容进程内 ONNX 与外部 Ollama 视觉模型容器。
/// </summary>
public interface IAutoTaggerProvider
{
    string ProviderName { get; }
    string ModelVersion { get; }

    Task<AutoTaggingOutput> PredictAsync(
        AutoTaggingInput input,
        CancellationToken cancellationToken = default);
}
