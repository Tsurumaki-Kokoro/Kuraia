using IllustrationManagerBackend.Application.Duplicates;
using IllustrationManagerBackend.Services.Jobs;

namespace IllustrationManagerBackend.Services.Duplicates;

public interface IDuplicateService
{
    Task<DuplicatePageResponseDto> GetDuplicateGroupsPageAsync(
        DuplicateQueryParameters query,
        CancellationToken cancellationToken = default);

    Task<DuplicateScanResultDto> RebuildSnapshotsAsync(
        IJobProgressReporter? progressReporter = null,
        CancellationToken cancellationToken = default);

    Task RefreshChecksumsAsync(
        IEnumerable<string> checksums,
        CancellationToken cancellationToken = default);

    Task<ResolveDuplicatesResultDto> ResolveDuplicatesAsync(
        ResolveDuplicatesRequest request,
        CancellationToken cancellationToken = default);
}
