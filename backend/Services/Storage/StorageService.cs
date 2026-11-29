using System.Text.RegularExpressions;
using Kuraia.Backend.Application.Initialization;
using Kuraia.Backend.Application.Storage;
using Kuraia.Backend.Domain;
using Kuraia.Backend.Infrastructure.Persistence;
using Kuraia.Backend.Services.Duplicates;
using Kuraia.Backend.Services.Jobs;
using Kuraia.Backend.Services.Paths;
using Microsoft.EntityFrameworkCore;

namespace Kuraia.Backend.Services.Storage;

public partial class StorageService : IStorageService
{
    private static readonly StringComparison PathComparison = OperatingSystem.IsLinux()
        ? StringComparison.Ordinal
        : StringComparison.OrdinalIgnoreCase;

    private readonly AppDbContext _dbContext;
    private readonly IStoragePathResolver _storagePathResolver;
    private readonly IThumbnailPathService _thumbnailPathService;
    private readonly IDuplicateService _duplicateService;

    public StorageService(
        AppDbContext dbContext,
        IStoragePathResolver storagePathResolver,
        IThumbnailPathService thumbnailPathService,
        IDuplicateService duplicateService)
    {
        _dbContext = dbContext;
        _storagePathResolver = storagePathResolver;
        _thumbnailPathService = thumbnailPathService;
        _duplicateService = duplicateService;
    }

    [GeneratedRegex("^[a-z0-9][a-z0-9_-]{0,63}$")]
    private static partial Regex RootNameRegex();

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
                Id = root.Id,
                Name = root.Name,
                DisplayName = string.IsNullOrWhiteSpace(root.DisplayName) ? root.Name : root.DisplayName,
                RootDirectory = root.RootDirectory,
                FileCount = stat?.FileCount ?? 0,
                MissingFileCount = stat?.MissingFileCount ?? 0,
                IsConfigured = true,
                IsOnline = _storagePathResolver.IsRootOnline(root),
                IsReadOnly = root.ReadOnly,
                SentinelFile = root.SentinelFile,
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
                    DisplayName = stat.Source,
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

    public Task<MediaBrowseResultDto> BrowseMediaDirectoriesAsync(
        string? relativePath,
        CancellationToken cancellationToken = default)
    {
        var mediaRoot = _storagePathResolver.GetMediaRoot();
        if (string.IsNullOrWhiteSpace(mediaRoot) || !Directory.Exists(mediaRoot))
        {
            return Task.FromResult(new MediaBrowseResultDto
            {
                MediaRootConfigured = false,
                MediaRootPath = mediaRoot
            });
        }

        var fullMediaRoot = NormalizeFullPath(mediaRoot);
        if (!_storagePathResolver.TryResolveWithinMediaRoot(relativePath, out var targetDir) || !Directory.Exists(targetDir))
        {
            throw new ArgumentException("Target directory does not exist or is outside Storage:MediaRoot.");
        }

        var currentRel = Path.GetRelativePath(fullMediaRoot, targetDir).Replace('\\', '/');
        if (currentRel == ".")
        {
            currentRel = string.Empty;
        }

        string? parentPath = null;
        if (!string.IsNullOrEmpty(currentRel))
        {
            var lastSlash = currentRel.LastIndexOf('/');
            parentPath = lastSlash > 0 ? currentRel[..lastSlash] : string.Empty;
        }

        var existingRoots = _storagePathResolver.GetConfiguredRoots()
            .Where(r => !string.IsNullOrWhiteSpace(r.RootDirectory))
            .Select(r => new { r.Name, FullPath = NormalizeFullPath(r.RootDirectory) })
            .ToList();

        var entries = new List<MediaDirectoryEntryDto>();
        foreach (var dirPath in Directory.EnumerateDirectories(targetDir).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
        {
            var dirName = Path.GetFileName(dirPath);
            if (string.IsNullOrWhiteSpace(dirName) || dirName.StartsWith('.'))
            {
                continue;
            }

            var fullEntry = NormalizeFullPath(dirPath);
            var relEntry = Path.GetRelativePath(fullMediaRoot, fullEntry).Replace('\\', '/');
            var overlapping = existingRoots.FirstOrDefault(r => PathsOverlap(fullEntry, r.FullPath));

            entries.Add(new MediaDirectoryEntryDto
            {
                Name = dirName,
                RelativePath = relEntry,
                FullPath = fullEntry,
                IsUsedByRoot = overlapping != null,
                UsedByRootName = overlapping?.Name
            });
        }

        return Task.FromResult(new MediaBrowseResultDto
        {
            MediaRootConfigured = true,
            MediaRootPath = fullMediaRoot,
            CurrentPath = currentRel,
            ParentPath = parentPath,
            Entries = entries
        });
    }

    public async Task<StorageRootStatDto> CreateRootAsync(
        CreateStorageRootRequest request,
        CancellationToken cancellationToken = default)
    {
        var name = (request.Name ?? string.Empty).Trim().ToLowerInvariant();
        if (!RootNameRegex().IsMatch(name))
        {
            throw new ArgumentException("Library identifier must match ^[a-z0-9][a-z0-9_-]{0,63}$.");
        }

        var displayName = (request.DisplayName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(displayName) || displayName.Length > 128)
        {
            throw new ArgumentException("Library display name is required and must be at most 128 characters.");
        }

        if (!_storagePathResolver.TryResolveWithinMediaRoot(request.RelativePath, out var resolvedDir) ||
            !Directory.Exists(resolvedDir))
        {
            throw new ArgumentException("Selected directory does not exist or is outside Storage:MediaRoot.");
        }

        var normalizedDir = NormalizeFullPath(resolvedDir);
        var existingRoots = _storagePathResolver.GetConfiguredRoots();

        if (existingRoots.Any(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException($"A library with identifier '{name}' already exists.");
        }

        var overlap = existingRoots.FirstOrDefault(r =>
            !string.IsNullOrWhiteSpace(r.RootDirectory) &&
            PathsOverlap(normalizedDir, NormalizeFullPath(r.RootDirectory)));
        if (overlap != null)
        {
            throw new InvalidOperationException(
                $"Selected directory overlaps with existing library '{overlap.Name}' ({overlap.RootDirectory}).");
        }

        var sentinel = string.IsNullOrWhiteSpace(request.SentinelFile) ? null : request.SentinelFile.Trim();
        if (sentinel is { Length: > 128 })
        {
            throw new ArgumentException("Sentinel file name must be at most 128 characters.");
        }

        var now = DateTimeOffset.UtcNow;
        var entity = new ManagedStorageRoot
        {
            Id = Guid.NewGuid(),
            Name = name,
            DisplayName = displayName,
            RootDirectory = normalizedDir,
            ReadOnly = request.ReadOnly,
            SentinelFile = sentinel,
            AutoTagOnImport = request.AutoTagOnImport,
            AutoPixivSyncOnImport = request.AutoPixivSyncOnImport,
            CreatedAt = now,
            UpdatedAt = now
        };

        _dbContext.ManagedStorageRoots.Add(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await _storagePathResolver.ReloadManagedRootsAsync(cancellationToken);

        return new StorageRootStatDto
        {
            Id = entity.Id,
            Name = entity.Name,
            DisplayName = entity.DisplayName,
            RootDirectory = entity.RootDirectory,
            FileCount = 0,
            MissingFileCount = 0,
            IsConfigured = true,
            IsOnline = _storagePathResolver.IsRootOnline(entity.Name),
            IsReadOnly = entity.ReadOnly,
            SentinelFile = entity.SentinelFile,
            AutoTagOnImport = entity.AutoTagOnImport,
            AutoPixivSyncOnImport = entity.AutoPixivSyncOnImport
        };
    }

    public async Task<StorageRootStatDto?> UpdateRootAsync(
        string rootName,
        UpdateStorageRootRequest request,
        CancellationToken cancellationToken = default)
    {
        var normalizedName = (rootName ?? string.Empty).Trim().ToLowerInvariant();
        var entity = await _dbContext.ManagedStorageRoots
            .FirstOrDefaultAsync(r => r.Name == normalizedName, cancellationToken);

        if (entity == null)
        {
            return null;
        }

        var displayName = (request.DisplayName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(displayName) || displayName.Length > 128)
        {
            throw new ArgumentException("Library display name is required and must be at most 128 characters.");
        }

        var sentinel = string.IsNullOrWhiteSpace(request.SentinelFile) ? null : request.SentinelFile.Trim();
        if (sentinel is { Length: > 128 })
        {
            throw new ArgumentException("Sentinel file name must be at most 128 characters.");
        }

        entity.DisplayName = displayName;
        entity.ReadOnly = request.ReadOnly;
        entity.SentinelFile = sentinel;
        entity.AutoTagOnImport = request.AutoTagOnImport;
        entity.AutoPixivSyncOnImport = request.AutoPixivSyncOnImport;
        entity.UpdatedAt = DateTimeOffset.UtcNow;

        await _dbContext.SaveChangesAsync(cancellationToken);
        await _storagePathResolver.ReloadManagedRootsAsync(cancellationToken);

        var stats = await GetRootStatsAsync(cancellationToken);
        return stats.FirstOrDefault(s => string.Equals(s.Name, entity.Name, StringComparison.OrdinalIgnoreCase));
    }

    public async Task<DeleteStorageRootResultDto?> DeleteRootAsync(
        string rootName,
        bool purgeDatabaseRecords,
        CancellationToken cancellationToken = default)
    {
        var normalizedName = (rootName ?? string.Empty).Trim().ToLowerInvariant();
        var entity = await _dbContext.ManagedStorageRoots
            .FirstOrDefaultAsync(r => r.Name == normalizedName, cancellationToken);

        if (entity == null)
        {
            return null;
        }

        var hasActiveInit = await _dbContext.LibraryInitializationRuns
            .AsNoTracking()
            .AnyAsync(r => InitializationRunStatuses.ActiveOrPaused.Contains(r.Status), cancellationToken);
        if (hasActiveInit)
        {
            throw new InvalidOperationException("Cannot remove a library while a Library Initialization run is active or paused.");
        }

        var purgedFiles = 0;
        var purgedIllustrations = 0;
        var deletedThumbnails = 0;

        _dbContext.ManagedStorageRoots.Remove(entity);

        if (purgeDatabaseRecords)
        {
            var files = await _dbContext.IllustrationFiles
                .Where(f => f.RootName == entity.Name)
                .ToListAsync(cancellationToken);

            var candidateIllustIds = files.Select(f => f.IllustrationId).Distinct().ToList();
            var affectedChecksums = files
                .Select(f => f.Checksum)
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Distinct(StringComparer.Ordinal)
                .ToList();
            var thumbPaths = files
                .Select(f => f.ThumbnailPath)
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Distinct(StringComparer.Ordinal)
                .ToList();

            purgedFiles = files.Count;
            _dbContext.IllustrationFiles.RemoveRange(files);
            await _dbContext.SaveChangesAsync(cancellationToken);

            foreach (var relThumb in thumbPaths)
            {
                try
                {
                    var phys = _thumbnailPathService.GetPhysicalPath(relThumb!);
                    if (File.Exists(phys))
                    {
                        File.Delete(phys);
                        deletedThumbnails++;
                    }
                }
                catch
                {
                    // Best-effort thumbnail cleanup; never touch original files.
                }
            }

            if (candidateIllustIds.Count > 0)
            {
                var orphanIllusts = await _dbContext.Illustrations
                    .Where(i => candidateIllustIds.Contains(i.Id) && !i.Files.Any())
                    .ToListAsync(cancellationToken);
                purgedIllustrations = orphanIllusts.Count;
                if (orphanIllusts.Count > 0)
                {
                    _dbContext.Illustrations.RemoveRange(orphanIllusts);
                    await _dbContext.SaveChangesAsync(cancellationToken);
                }
            }

            if (affectedChecksums.Count > 0)
            {
                await _duplicateService.RefreshChecksumsAsync(affectedChecksums, cancellationToken);
            }
        }
        else
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        await _storagePathResolver.ReloadManagedRootsAsync(cancellationToken);

        return new DeleteStorageRootResultDto
        {
            Name = entity.Name,
            PurgedIllustrations = purgedIllustrations,
            PurgedFiles = purgedFiles,
            DeletedThumbnails = deletedThumbnails
        };
    }

    private static string NormalizeFullPath(string path)
    {
        return Path.GetFullPath(path)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    private static bool PathsOverlap(string pathA, string pathB)
    {
        return string.Equals(pathA, pathB, PathComparison) ||
               pathA.StartsWith(pathB + Path.DirectorySeparatorChar, PathComparison) ||
               pathB.StartsWith(pathA + Path.DirectorySeparatorChar, PathComparison);
    }
}
