using Kuraia.Backend.Application.Illustrations;
using Kuraia.Backend.Application.Jobs;

namespace Kuraia.Backend.Services.Jobs;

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
