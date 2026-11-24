using IllustrationManagerBackend.Application.Illustrations;
using IllustrationManagerBackend.Application.Jobs;

namespace IllustrationManagerBackend.Services.Jobs;

public interface IBackgroundJobService
{
    Task<BackgroundJobDto> EnqueueAsync(
        string jobType,
        string? payloadJson = null,
        CancellationToken cancellationToken = default);

    Task<PagedResult<BackgroundJobDto>> GetJobsAsync(
        BackgroundJobQueryParameters query,
        CancellationToken cancellationToken = default);

    Task<List<BackgroundJobDto>> GetActiveJobsAsync(CancellationToken cancellationToken = default);

    Task<BackgroundJobDto?> GetJobByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<BackgroundJobDto?> CancelJobAsync(Guid id, CancellationToken cancellationToken = default);
}
