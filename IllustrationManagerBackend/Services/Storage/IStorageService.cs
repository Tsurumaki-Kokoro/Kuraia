using IllustrationManagerBackend.Application.Storage;
using IllustrationManagerBackend.Services.Jobs;

namespace IllustrationManagerBackend.Services.Storage;

public interface IStorageService
{
    Task<List<StorageRootStatDto>> GetRootStatsAsync(CancellationToken cancellationToken = default);
    Task<ScanMissingResultDto> ScanMissingFilesAsync(
        IJobProgressReporter? progressReporter = null,
        CancellationToken cancellationToken = default);
    Task<BrowseResultDto?> BrowseDirectoryAsync(string rootName, string relativePath, CancellationToken cancellationToken = default);
}
