using System.Collections.Concurrent;
using System.Threading.Channels;
using IllustrationManagerBackend.Application.Jobs;

namespace IllustrationManagerBackend.Services.Jobs;

public enum JobResourceSlot
{
    LocalIo,
    AiInference,
    ExternalSync
}

/// <summary>
/// 管理按资源分槽的任务队列与运行中任务的协作取消令牌。
/// </summary>
public sealed class BackgroundJobCoordinator
{
    private readonly Channel<Guid> _localIoChannel = Channel.CreateUnbounded<Guid>();
    private readonly Channel<Guid> _aiInferenceChannel = Channel.CreateUnbounded<Guid>();
    private readonly Channel<Guid> _externalSyncChannel = Channel.CreateUnbounded<Guid>();
    private readonly ConcurrentDictionary<Guid, CancellationTokenSource> _runningTokens = new();

    public static JobResourceSlot GetSlotForJobType(string jobType)
    {
        return jobType switch
        {
            BackgroundJobTypes.PixaiTag => JobResourceSlot.AiInference,
            BackgroundJobTypes.PixivSync => JobResourceSlot.ExternalSync,
            _ => JobResourceSlot.LocalIo
        };
    }

    public ChannelReader<Guid> GetReader(JobResourceSlot slot)
    {
        return GetChannel(slot).Reader;
    }

    public void Enqueue(Guid jobId, string jobType)
    {
        var slot = GetSlotForJobType(jobType);
        GetChannel(slot).Writer.TryWrite(jobId);
    }

    public CancellationTokenSource RegisterRunning(Guid jobId, CancellationToken hostStoppingToken)
    {
        var linked = CancellationTokenSource.CreateLinkedTokenSource(hostStoppingToken);
        _runningTokens[jobId] = linked;
        return linked;
    }

    public void UnregisterRunning(Guid jobId)
    {
        if (_runningTokens.TryRemove(jobId, out var cts))
        {
            cts.Dispose();
        }
    }

    public bool TryCancelRunning(Guid jobId)
    {
        if (_runningTokens.TryGetValue(jobId, out var cts))
        {
            try
            {
                cts.Cancel();
            }
            catch (ObjectDisposedException)
            {
                return false;
            }
            return true;
        }

        return false;
    }

    private Channel<Guid> GetChannel(JobResourceSlot slot)
    {
        return slot switch
        {
            JobResourceSlot.AiInference => _aiInferenceChannel,
            JobResourceSlot.ExternalSync => _externalSyncChannel,
            _ => _localIoChannel
        };
    }
}
