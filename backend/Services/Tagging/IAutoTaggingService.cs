using Kuraia.Backend.Application.Tagging;
using Kuraia.Backend.Services.Jobs;

namespace Kuraia.Backend.Services.Tagging;

public interface IAutoTaggingService
{
    Task<AutoTaggingStatusDto> GetStatusAsync(CancellationToken cancellationToken = default);

    Task<AutoTaggingJobResultDto> RunTaggingAsync(
        RunAutoTaggingJobRequest request,
        IJobProgressReporter? progressReporter = null,
        CancellationToken cancellationToken = default);
}
