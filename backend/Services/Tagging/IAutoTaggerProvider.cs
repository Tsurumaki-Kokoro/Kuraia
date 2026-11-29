using Kuraia.Backend.Application.Tagging;

namespace Kuraia.Backend.Services.Tagging;

public sealed record AutoTaggingInput(
    Guid IllustrationId,
    string PhysicalFilePath,
    float ConfidenceThreshold = 0.35f,
    IReadOnlyDictionary<string, float>? CategoryThresholds = null,
    int? MaxTags = null);

public sealed record PredictedTag(
    string Name,
    string? Category,
    float? Confidence);

public sealed record AutoTaggingOutput(
    IReadOnlyList<PredictedTag> Tags,
    string? Rating = null,
    string? Caption = null);

public sealed record AutoTaggerProviderStatus(
    string ProviderName,
    string ModelVersion,
    bool IsReady,
    string? Reason,
    string? ModelPath,
    string ExecutionProvider);

/// <summary>
/// 自动打标模型提供方统一抽象，同时兼容进程内 ONNX 与外部 Ollama/OpenAI 视觉模型容器。
/// </summary>
public interface IAutoTaggerProvider
{
    string ProviderName { get; }
    string ModelVersion { get; }

    AutoTaggerProviderStatus GetStatus();

    Task<AutoTaggingOutput> PredictAsync(
        AutoTaggingInput input,
        CancellationToken cancellationToken = default);

    Task<AutoTaggerProviderStatus> GetStatusAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(GetStatus());

    /// <summary>
    /// 任务结束后释放大模型权重与临时缓冲，避免长期常驻占用数 GB 内存。
    /// </summary>
    void ReleaseResources() { }

    Task ReleaseResourcesAsync(CancellationToken cancellationToken = default)
    {
        ReleaseResources();
        return Task.CompletedTask;
    }
}

public sealed record AutoTaggingBatchItemResult(
    AutoTaggingOutput? Output,
    string? ErrorMessage);

public interface IMultiNodeAutoTaggerProvider : IAutoTaggerProvider
{
    Task<IReadOnlyList<AutoTaggerNodeStatusDto>> GetNodeStatusesAsync(CancellationToken cancellationToken = default);
    AutoTaggerProviderStatus BuildAggregateStatus(IReadOnlyList<AutoTaggerNodeStatusDto> nodes);
    Task<AutoTaggingOutput> PredictOnNodeAsync(string nodeBaseUrl, AutoTaggingInput input, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AutoTaggingBatchItemResult>> PredictBatchOnNodeAsync(string nodeBaseUrl, IReadOnlyList<AutoTaggingInput> inputs, CancellationToken cancellationToken = default);
    Task ReleaseNodeResourcesAsync(string nodeBaseUrl, CancellationToken cancellationToken = default);
}

public interface IAutoTaggerProviderResolver
{
    IAutoTaggerProvider Resolve(string? providerName = null);
    IReadOnlyList<AutoTaggerProviderStatus> GetAllStatuses();
}
