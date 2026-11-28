using IllustrationManagerBackend.Application.Storage;
using IllustrationManagerBackend.Infrastructure.Persistence;
using IllustrationManagerBackend.Services.Jobs;
using IllustrationManagerBackend.Services.Paths;
using Microsoft.EntityFrameworkCore;

namespace IllustrationManagerBackend.Services.Storage;

public class StorageService : IStorageService
{
    private readonly AppDbContext _dbContext;
    private readonly IStoragePathResolver _storagePathResolver;

    public StorageService(
        AppDbContext dbContext,
        IStoragePathResolver storagePathResolver)
    {
        _dbContext = dbContext;
        _storagePathResolver = storagePathResolver;
    }

    public async Task<List<StorageRootStatDto>> GetRootStatsAsync(CancellationToken cancellationToken = default)
    {
        var dbStats = await _dbContext.IllustrationFiles
            .GroupBy(f => f.RootName)
            .Select(g => new
            {
                Source = g.Key ?? string.Empty,
                FileCount = g.Count(),
                MissingFileCount = g.Count(f => f.IsMissing)
            })
            .ToListAsync(cancellationToken);

        var roots = _storagePathResolver.GetConfiguredRoots();
        var result = new List<StorageRootStatDto>();

        foreach (var root in roots)
        {
            var stat = dbStats.FirstOrDefault(s =>
                string.Equals(s.Source, root.Name, StringComparison.OrdinalIgnoreCase));
            result.Add(new StorageRootStatDto
            {
                Name = root.Name,
                RootDirectory = root.RootDirectory,
                FileCount = stat?.FileCount ?? 0,
                MissingFileCount = stat?.MissingFileCount ?? 0,
                IsConfigured = true,
                IsOnline = _storagePathResolver.IsRootOnline(root),
                IsReadOnly = root.ReadOnly,
                AutoTagOnImport = root.AutoTagOnImport,
                AutoPixivSyncOnImport = root.AutoPixivSyncOnImport
            });
        }

        var configuredNames = roots
            .Select(r => r.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var stat in dbStats)
        {
            if (!configuredNames.Contains(stat.Source))
            {
                result.Add(new StorageRootStatDto
                {
                    Name = stat.Source,
                    RootDirectory = string.Empty,
                    FileCount = stat.FileCount,
                    MissingFileCount = stat.MissingFileCount,
                    IsConfigured = false,
                    IsOnline = false,
                    IsReadOnly = false
                });
            }
        }

        return result;
    }

    public async Task<ScanMissingResultDto> ScanMissingFilesAsync(
        IJobProgressReporter? progressReporter = null,
        CancellationToken cancellationToken = default)
    {
        var files = await _dbContext.IllustrationFiles
            .Include(f => f.Illustration)
            .ToListAsync(cancellationToken);

        if (files.Count == 0)
        {
            return new ScanMissingResultDto();
        }

        int totalScanned = 0;
        int newlyMissing = 0;
        int newlyFound = 0;

        if (progressReporter != null)
        {
            await progressReporter.ReportAsync(
                new JobProgressSnapshot(files.Count, 0, 0, 0, 0, null),
                force: true,
                cancellationToken);
        }

        for (var i = 0; i < files.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var file = files[i];
            var rootName = !string.IsNullOrWhiteSpace(file.RootName) ? file.RootName : file.Illustration.Source;
            if (!_storagePathResolver.IsRootOnline(rootName))
            {
                continue;
            }

            var rootDir = _storagePathResolver.ResolveRootDirectory(rootName);
            if (string.IsNullOrWhiteSpace(rootDir))
            {
                continue;
            }

            if (!_storagePathResolver.TryResolveWithinRoot(rootDir, file.FilePath, out var physicalPath))
            {
                continue;
            }

            totalScanned++;
            var exists = System.IO.File.Exists(physicalPath);

            if (!exists && !file.IsMissing)
            {
                file.IsMissing = true;
                newlyMissing++;
            }
            else if (exists && file.IsMissing)
            {
                file.IsMissing = false;
                newlyFound++;
            }

            if (progressReporter != null)
            {
                await progressReporter.ReportAsync(
                    new JobProgressSnapshot(files.Count, i + 1, totalScanned, 0, 0, file.FilePath),
                    force: false,
                    cancellationToken);
            }
        }

        if (newlyMissing > 0 || newlyFound > 0)
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        if (progressReporter != null)
        {
            await progressReporter.ReportAsync(
                new JobProgressSnapshot(files.Count, files.Count, totalScanned, 0, 0, null),
                force: true,
                cancellationToken);
        }

        return new ScanMissingResultDto
        {
            TotalScanned = totalScanned,
            NewlyMissing = newlyMissing,
            NewlyFound = newlyFound
        };
    }

    public async Task<BrowseResultDto?> BrowseDirectoryAsync(
        string rootName, string relativePath, CancellationToken cancellationToken = default)
    {
        var browsePath = _storagePathResolver.ResolveBrowseDirectory(rootName, relativePath, out var rootDir);
        if (string.IsNullOrWhiteSpace(browsePath) || string.IsNullOrWhiteSpace(rootDir))
            return null;

        if (!Directory.Exists(browsePath))
            return null;

        // Build a lookup from relative file path to illustration info
        var relativePaths = new List<string>();
        try
        {
            var entries = new DirectoryInfo(browsePath).GetFileSystemInfos();
            foreach (var entry in entries)
            {
                var entryRelPath = Path.GetRelativePath(rootDir, entry.FullName);
                relativePaths.Add(entryRelPath.Replace('\\', '/'));
            }
        }
        catch
        {
            return null;
        }

        var sourceNames = GetBrowseSourceNames(rootName);
        var fileLookup = await _dbContext.IllustrationFiles
            .Where(f => relativePaths.Contains(f.FilePath) &&
                        sourceNames.Contains(f.RootName))
            .Select(f => new { f.FilePath })
            .ToListAsync(cancellationToken);

        var hasIllustrationSet = fileLookup.Select(f => f.FilePath).ToHashSet();

        var result = new BrowseResultDto
        {
            RootName = rootName,
            Path = string.IsNullOrEmpty(relativePath) ? "/" : relativePath
        };

        try
        {
            foreach (var entry in new DirectoryInfo(browsePath).GetFileSystemInfos())
            {
                var entryRelPath = Path.GetRelativePath(rootDir, entry.FullName).Replace('\\', '/');
                var isDir = entry is DirectoryInfo;

                result.Entries.Add(new BrowseEntryDto
                {
                    Name = entry.Name,
                    RelativePath = entryRelPath,
                    IsDirectory = isDir,
                    HasIllustration = !isDir && hasIllustrationSet.Contains(entryRelPath),
                    FileSizeBytes = isDir ? null : ((FileInfo)entry).Length
                });
            }
        }
        catch
        {
            return null;
        }

        return result;
    }

    private List<string> GetBrowseSourceNames(string rootName)
    {
        var sourceNames = new List<string> { rootName };

        if (_storagePathResolver.GetConfiguredRoots().Count <= 1)
        {
            sourceNames.Add(string.Empty);
        }

        return sourceNames.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }
}
