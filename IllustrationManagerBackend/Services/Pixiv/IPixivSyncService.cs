using IllustrationManagerBackend.Application.Pixiv;
using IllustrationManagerBackend.Services.Jobs;

namespace IllustrationManagerBackend.Services.Pixiv;

public interface IPixivSyncService
{
    Task<PixivStatusDto> GetStatusAsync(CancellationToken cancellationToken = default);

    Task<BindPixivResultDto?> BindAndOptionallySyncAsync(
        Guid illustrationId,
        BindPixivRequest request,
        CancellationToken cancellationToken = default);

    Task<PixivSyncJobResultDto> RunSyncAsync(
        RunPixivSyncJobRequest request,
        IJobProgressReporter? progressReporter = null,
        CancellationToken cancellationToken = default);
}
