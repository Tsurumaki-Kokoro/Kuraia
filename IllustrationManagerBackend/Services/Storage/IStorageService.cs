using IllustrationManagerBackend.Application.Storage;

namespace IllustrationManagerBackend.Services.Storage;

public interface IStorageService
{
    Task<List<StorageRootStatDto>> GetRootStatsAsync(CancellationToken cancellationToken = default);
    Task<ScanMissingResultDto> ScanMissingFilesAsync(CancellationToken cancellationToken = default);
    Task<BrowseResultDto?> BrowseDirectoryAsync(string rootName, string relativePath, CancellationToken cancellationToken = default);
}
