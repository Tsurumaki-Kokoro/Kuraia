using Kuraia.Backend.Application.Pixiv;
using Kuraia.Backend.Services.Jobs;

namespace Kuraia.Backend.Services.Pixiv;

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
