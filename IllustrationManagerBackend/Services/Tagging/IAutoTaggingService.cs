using IllustrationManagerBackend.Application.Tagging;
using IllustrationManagerBackend.Services.Jobs;

namespace IllustrationManagerBackend.Services.Tagging;

public interface IAutoTaggingService
{
    Task<AutoTaggingStatusDto> GetStatusAsync(CancellationToken cancellationToken = default);

    Task<AutoTaggingJobResultDto> RunTaggingAsync(
        RunAutoTaggingJobRequest request,
        IJobProgressReporter? progressReporter = null,
        CancellationToken cancellationToken = default);
}
