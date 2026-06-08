using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using IllustrationManagerBackend.Application.Storage;
using IllustrationManagerBackend.Configuration;
using IllustrationManagerBackend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace IllustrationManagerBackend.Services.Storage;

public class StorageService : IStorageService
{
    private readonly AppDbContext _dbContext;
    private readonly StorageOptions _storageOptions;
    private readonly StorageRootOptions _storageRootOptions;

    public StorageService(
        AppDbContext dbContext,
        IOptions<StorageOptions> storageOptions,
        IOptions<StorageRootOptions> storageRootOptions)
    {
        _dbContext = dbContext;
        _storageOptions = storageOptions.Value;
        _storageRootOptions = storageRootOptions.Value;
    }

    public async Task<List<StorageRootStatDto>> GetRootStatsAsync(CancellationToken cancellationToken = default)
    {
        var dbStats = await _dbContext.IllustrationFiles
            .GroupBy(f => f.Illustration.Source)
            .Select(g => new
            {
                Source = g.Key ?? string.Empty,
                FileCount = g.Count(),
                MissingFileCount = g.Count(f => f.IsMissing)
            })
            .ToListAsync(cancellationToken);

        var roots = _storageRootOptions.Roots;

        if (roots.Count == 0)
        {
            roots = new List<StorageRoot>
            {
                new StorageRoot
                {
                    Name = _storageOptions.DefaultRootName ?? "default",
                    RootDirectory = _storageOptions.RootDirectory
                }
            };
        }

        var result = new List<StorageRootStatDto>();

        foreach (var root in roots)
        {
            var stat = dbStats.FirstOrDefault(s => s.Source == root.Name);
            result.Add(new StorageRootStatDto
            {
                Name = root.Name,
                RootDirectory = root.RootDirectory,
                FileCount = stat?.FileCount ?? 0,
                MissingFileCount = stat?.MissingFileCount ?? 0,
                IsConfigured = true
            });
        }

        var configuredNames = roots.Select(r => r.Name).ToHashSet();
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
                    IsConfigured = false
                });
            }
        }

        return result;
    }

    public async Task<ScanMissingResultDto> ScanMissingFilesAsync(CancellationToken cancellationToken = default)
    {
        var files = await _dbContext.IllustrationFiles
            .Include(f => f.Illustration)
            .ToListAsync(cancellationToken);

        if (files.Count == 0)
        {
            return new ScanMissingResultDto();
        }

        var rootMap = BuildRootMap();
        int totalScanned = 0;
        int newlyMissing = 0;
        int newlyFound = 0;

        foreach (var file in files)
        {
            if (!TryGetRootDirectory(rootMap, file.Illustration.Source, out var rootDir))
            {
                continue;
            }

            totalScanned++;
            var physicalPath = Path.Combine(rootDir, file.FilePath.TrimStart('/', '\\'));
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
        }

        if (newlyMissing > 0 || newlyFound > 0)
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return new ScanMissingResultDto
        {
            TotalScanned = totalScanned,
            NewlyMissing = newlyMissing,
            NewlyFound = newlyFound
        };
    }

    private Dictionary<string, string> BuildRootMap()
    {
        var rootMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (_storageRootOptions.Roots.Count > 0)
        {
            foreach (var root in _storageRootOptions.Roots)
            {
                if (string.IsNullOrWhiteSpace(root.Name) || string.IsNullOrWhiteSpace(root.RootDirectory))
                {
                    continue;
                }

                rootMap[root.Name] = root.RootDirectory;
            }

            return rootMap;
        }

        if (!string.IsNullOrWhiteSpace(_storageOptions.RootDirectory))
        {
            rootMap[_storageOptions.DefaultRootName ?? "default"] = _storageOptions.RootDirectory;
            rootMap[string.Empty] = _storageOptions.RootDirectory;
        }

        return rootMap;
    }

    private static bool TryGetRootDirectory(
        IReadOnlyDictionary<string, string> rootMap,
        string? source,
        out string rootDirectory)
    {
        var key = source ?? string.Empty;
        if (rootMap.TryGetValue(key, out var configuredRootDirectory) &&
            !string.IsNullOrWhiteSpace(configuredRootDirectory))
        {
            rootDirectory = configuredRootDirectory;
            return true;
        }

        rootDirectory = string.Empty;
        return false;
    }

    public async Task<BrowseResultDto?> BrowseDirectoryAsync(
        string rootName, string relativePath, CancellationToken cancellationToken = default)
    {
        var root = _storageRootOptions.Roots.FirstOrDefault(r => r.Name == rootName);
        string? rootDir;

        if (root != null)
        {
            rootDir = root.RootDirectory;
        }
        else if (_storageRootOptions.Roots.Count == 0)
        {
            rootDir = _storageOptions.RootDirectory;
        }
        else
        {
            return null;
        }

        if (string.IsNullOrEmpty(rootDir))
            return null;

        var browsePath = string.IsNullOrEmpty(relativePath)
            ? rootDir
            : Path.Combine(rootDir, relativePath.TrimStart('/', '\\'));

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
                        sourceNames.Contains(f.Illustration.Source ?? string.Empty))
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

        if (_storageRootOptions.Roots.Count == 0)
        {
            sourceNames.Add(string.Empty);
        }

        return sourceNames.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }
}
