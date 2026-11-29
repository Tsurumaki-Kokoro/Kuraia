using System.Text.Json;
using Kuraia.Backend.Application.Duplicates;
using Kuraia.Backend.Application.Jobs;
using Kuraia.Backend.Domain;
using Kuraia.Backend.Infrastructure.Persistence;
using Kuraia.Backend.Services.Jobs;
using Kuraia.Backend.Services.Paths;
using Microsoft.EntityFrameworkCore;

namespace Kuraia.Backend.Services.Duplicates;

public class DuplicateService : IDuplicateService
{
    private const string DuplicateScanMetaKey = "duplicate-scan-meta";
    private const int SnapshotBatchSize = 1000;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly HashSet<string> ValidStrategies = new(StringComparer.OrdinalIgnoreCase)
    {
        "earliest",
        "latest",
        "shortest-path",
        "longest-path",
        "keep-file"
    };

    private readonly AppDbContext _dbContext;
    private readonly IStoragePathResolver _storagePathResolver;
    private readonly IThumbnailPathService _thumbnailPathService;

    public DuplicateService(
        AppDbContext dbContext,
        IStoragePathResolver storagePathResolver,
        IThumbnailPathService thumbnailPathService)
    {
        _dbContext = dbContext;
        _storagePathResolver = storagePathResolver;
        _thumbnailPathService = thumbnailPathService;
    }

    public async Task<DuplicatePageResponseDto> GetDuplicateGroupsPageAsync(
        DuplicateQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 50);
        var sortBy = string.Equals(query.SortBy, "reclaimable", StringComparison.OrdinalIgnoreCase)
            ? "reclaimable"
            : "count";

        var isScanning = await _dbContext.BackgroundJobs
            .AsNoTracking()
            .AnyAsync(j =>
                j.JobType == BackgroundJobTypes.DuplicateScan &&
                (j.Status == BackgroundJobStatuses.Queued || j.Status == BackgroundJobStatuses.Running),
                cancellationToken);

        DateTimeOffset? lastScannedAt = null;
        var metaJson = await _dbContext.AppSettings
            .AsNoTracking()
            .Where(s => s.Key == DuplicateScanMetaKey)
            .Select(s => s.ValueJson)
            .FirstOrDefaultAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(metaJson))
        {
            try
            {
                var meta = JsonSerializer.Deserialize<DuplicateScanResultDto>(metaJson, JsonOptions);
                lastScannedAt = meta?.ScannedAt;
            }
            catch
            {
                // Ignore malformed metadata JSON.
            }
        }

        var summary = await _dbContext.DuplicateGroupSnapshots
            .AsNoTracking()
            .GroupBy(_ => 1)
            .Select(g => new
            {
                TotalGroups = g.Count(),
                TotalRedundantFiles = g.Sum(x => (long)(x.FileCount - 1)),
                TotalReclaimableBytes = g.Sum(x => x.ReclaimableBytes)
            })
            .SingleOrDefaultAsync(cancellationToken);

        var totalGroups = summary?.TotalGroups ?? 0;
        var totalPages = totalGroups == 0 ? 0 : (int)Math.Ceiling(totalGroups / (double)pageSize);

        if (totalGroups == 0)
        {
            return new DuplicatePageResponseDto
            {
                Page = page,
                PageSize = pageSize,
                TotalPages = 0,
                TotalGroups = 0,
                TotalRedundantFiles = 0,
                TotalReclaimableBytes = 0,
                LastScannedAt = lastScannedAt,
                IsScanning = isScanning,
                Items = new List<DuplicateGroupDto>()
            };
        }

        var orderedSnapshots = sortBy == "reclaimable"
            ? _dbContext.DuplicateGroupSnapshots
                .AsNoTracking()
                .OrderByDescending(d => d.ReclaimableBytes)
                .ThenByDescending(d => d.FileCount)
                .ThenBy(d => d.Checksum)
            : _dbContext.DuplicateGroupSnapshots
                .AsNoTracking()
                .OrderByDescending(d => d.FileCount)
                .ThenByDescending(d => d.TotalSizeBytes)
                .ThenBy(d => d.Checksum);

        var pageSnapshots = await orderedSnapshots
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var pageChecksums = pageSnapshots.Select(s => s.Checksum).ToList();
        if (pageChecksums.Count == 0)
        {
            return new DuplicatePageResponseDto
            {
                Page = page,
                PageSize = pageSize,
                TotalPages = totalPages,
                TotalGroups = totalGroups,
                TotalRedundantFiles = summary?.TotalRedundantFiles ?? 0,
                TotalReclaimableBytes = summary?.TotalReclaimableBytes ?? 0,
                LastScannedAt = lastScannedAt,
                IsScanning = isScanning,
                Items = new List<DuplicateGroupDto>()
            };
        }

        var files = await _dbContext.IllustrationFiles
            .AsNoTracking()
            .Where(f => !f.Illustration.IsDeleted && pageChecksums.Contains(f.Checksum))
            .Select(f => new
            {
                f.Id,
                f.Checksum,
                f.RootName,
                f.FileName,
                f.FilePath,
                f.FileSizeBytes,
                f.Width,
                f.Height,
                f.ThumbnailPath,
                f.LastModified,
                f.IsMissing,
                f.IllustrationId,
                IllustrationTitle = f.Illustration.Title,
                Source = f.Illustration.Source
            })
            .ToListAsync(cancellationToken);

        var filesByChecksum = files.GroupBy(f => f.Checksum)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);

        var items = new List<DuplicateGroupDto>(pageSnapshots.Count);
        foreach (var snap in pageSnapshots)
        {
            if (!filesByChecksum.TryGetValue(snap.Checksum, out var groupFiles) || groupFiles.Count <= 1)
            {
                continue;
            }

            items.Add(new DuplicateGroupDto
            {
                Checksum = snap.Checksum,
                Count = groupFiles.Count,
                TotalSizeBytes = groupFiles.Sum(f => f.FileSizeBytes),
                Files = groupFiles
                    .OrderBy(f => f.IsMissing)
                    .ThenBy(f => f.LastModified)
                    .ThenBy(f => f.FilePath, StringComparer.OrdinalIgnoreCase)
                    .Select(f => new DuplicateIllustrationDto
                    {
                        FileId = f.Id,
                        IllustrationId = f.IllustrationId,
                        Title = f.IllustrationTitle,
                        FileName = f.FileName,
                        FilePath = f.FilePath,
                        FileSizeBytes = f.FileSizeBytes,
                        Width = f.Width,
                        Height = f.Height,
                        ThumbnailPath = f.ThumbnailPath,
                        LastModified = f.LastModified,
                        IsMissing = f.IsMissing,
                        Source = !string.IsNullOrWhiteSpace(f.RootName) ? f.RootName : f.Source
                    })
                    .ToList()
            });
        }

        return new DuplicatePageResponseDto
        {
            Page = page,
            PageSize = pageSize,
            TotalPages = totalPages,
            TotalGroups = totalGroups,
            TotalRedundantFiles = summary?.TotalRedundantFiles ?? 0,
            TotalReclaimableBytes = summary?.TotalReclaimableBytes ?? 0,
            LastScannedAt = lastScannedAt,
            IsScanning = isScanning,
            Items = items
        };
    }

    public async Task<DuplicateScanResultDto> RebuildSnapshotsAsync(
        IJobProgressReporter? progressReporter = null,
        CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;

        if (progressReporter != null)
        {
            await progressReporter.ReportAsync(new JobProgressSnapshot(0, 0, 0, 0, 0, "Grouping checksums"), force: true, cancellationToken);
        }

        var rawGroups = await _dbContext.IllustrationFiles
            .AsNoTracking()
            .Where(f => !f.Illustration.IsDeleted && f.Checksum != "")
            .GroupBy(f => f.Checksum)
            .Where(g => g.Count() > 1)
            .Select(g => new
            {
                Checksum = g.Key,
                FileCount = g.Count(),
                TotalSizeBytes = g.Sum(x => x.FileSizeBytes),
                MinSizeBytes = g.Min(x => x.FileSizeBytes)
            })
            .ToListAsync(cancellationToken);

        await _dbContext.DuplicateGroupSnapshots.ExecuteDeleteAsync(cancellationToken);

        var totalGroups = rawGroups.Count;
        long totalRedundant = 0;
        long totalReclaimable = 0;

        var previousAutoDetect = _dbContext.ChangeTracker.AutoDetectChangesEnabled;
        _dbContext.ChangeTracker.AutoDetectChangesEnabled = false;
        try
        {
            var batch = new List<DuplicateGroupSnapshot>(SnapshotBatchSize);
            for (var i = 0; i < rawGroups.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var g = rawGroups[i];
                var reclaimable = Math.Max(0L, g.TotalSizeBytes - g.MinSizeBytes);
                totalRedundant += Math.Max(0, g.FileCount - 1);
                totalReclaimable += reclaimable;

                batch.Add(new DuplicateGroupSnapshot
                {
                    Checksum = g.Checksum,
                    FileCount = g.FileCount,
                    TotalSizeBytes = g.TotalSizeBytes,
                    ReclaimableBytes = reclaimable,
                    UpdatedAt = now
                });

                if (batch.Count >= SnapshotBatchSize)
                {
                    await _dbContext.DuplicateGroupSnapshots.AddRangeAsync(batch, cancellationToken);
                    await _dbContext.SaveChangesAsync(cancellationToken);
                    _dbContext.ChangeTracker.Clear();
                    batch.Clear();

                    if (progressReporter != null)
                    {
                        await progressReporter.ReportAsync(
                            new JobProgressSnapshot(totalGroups, i + 1, i + 1, 0, 0, null),
                            force: false,
                            cancellationToken);
                    }
                }
            }

            if (batch.Count > 0)
            {
                await _dbContext.DuplicateGroupSnapshots.AddRangeAsync(batch, cancellationToken);
                await _dbContext.SaveChangesAsync(cancellationToken);
                _dbContext.ChangeTracker.Clear();
            }
        }
        finally
        {
            _dbContext.ChangeTracker.AutoDetectChangesEnabled = previousAutoDetect;
        }

        var result = new DuplicateScanResultDto
        {
            GroupsFound = totalGroups,
            RedundantFiles = totalRedundant,
            ReclaimableBytes = totalReclaimable,
            ScannedAt = now
        };

        var metaJson = JsonSerializer.Serialize(result, JsonOptions);
        var setting = await _dbContext.AppSettings.FirstOrDefaultAsync(s => s.Key == DuplicateScanMetaKey, cancellationToken);
        if (setting == null)
        {
            _dbContext.AppSettings.Add(new AppSetting
            {
                Key = DuplicateScanMetaKey,
                ValueJson = metaJson,
                UpdatedAt = now
            });
        }
        else
        {
            setting.ValueJson = metaJson;
            setting.UpdatedAt = now;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        if (progressReporter != null)
        {
            await progressReporter.ReportAsync(
                new JobProgressSnapshot(totalGroups, totalGroups, totalGroups, 0, 0, null),
                force: true,
                cancellationToken);
        }

        return result;
    }

    public async Task RefreshChecksumsAsync(
        IEnumerable<string> checksums,
        CancellationToken cancellationToken = default)
    {
        var targetList = checksums
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (targetList.Count == 0)
        {
            return;
        }

        await _dbContext.DuplicateGroupSnapshots
            .Where(d => targetList.Contains(d.Checksum))
            .ExecuteDeleteAsync(cancellationToken);

        var updated = await _dbContext.IllustrationFiles
            .AsNoTracking()
            .Where(f => !f.Illustration.IsDeleted && targetList.Contains(f.Checksum))
            .GroupBy(f => f.Checksum)
            .Where(g => g.Count() > 1)
            .Select(g => new
            {
                Checksum = g.Key,
                FileCount = g.Count(),
                TotalSizeBytes = g.Sum(x => x.FileSizeBytes),
                MinSizeBytes = g.Min(x => x.FileSizeBytes)
            })
            .ToListAsync(cancellationToken);

        if (updated.Count > 0)
        {
            var now = DateTimeOffset.UtcNow;
            var entities = updated.Select(g => new DuplicateGroupSnapshot
            {
                Checksum = g.Checksum,
                FileCount = g.FileCount,
                TotalSizeBytes = g.TotalSizeBytes,
                ReclaimableBytes = Math.Max(0L, g.TotalSizeBytes - g.MinSizeBytes),
                UpdatedAt = now
            }).ToList();

            await _dbContext.DuplicateGroupSnapshots.AddRangeAsync(entities, cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<ResolveDuplicatesResultDto> ResolveDuplicatesAsync(
        ResolveDuplicatesRequest request,
        CancellationToken cancellationToken = default)
    {
        var strategy = string.IsNullOrWhiteSpace(request.Strategy)
            ? "earliest"
            : request.Strategy.Trim().ToLowerInvariant();

        if (!ValidStrategies.Contains(strategy))
        {
            throw new ArgumentException($"Unsupported duplicate resolution strategy: {request.Strategy}");
        }

        var targetChecksums = request.Checksums?
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c.Trim())
            .Distinct()
            .ToList();

        if (strategy == "keep-file")
        {
            if (!request.KeepFileId.HasValue || request.KeepFileId.Value == Guid.Empty)
            {
                throw new ArgumentException("keepFileId is required when strategy is 'keep-file'.");
            }

            if (targetChecksums is not { Count: 1 })
            {
                throw new ArgumentException("Exactly one checksum must be specified when strategy is 'keep-file'.");
            }
        }

        var checksumQuery = _dbContext.IllustrationFiles
            .Where(f => !f.Illustration.IsDeleted);

        if (targetChecksums is { Count: > 0 })
        {
            checksumQuery = checksumQuery.Where(f => targetChecksums.Contains(f.Checksum));
        }

        var duplicateChecksums = await checksumQuery
            .GroupBy(f => f.Checksum)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToListAsync(cancellationToken);

        var result = new ResolveDuplicatesResultDto();
        if (duplicateChecksums.Count == 0)
        {
            return result;
        }

        var files = await _dbContext.IllustrationFiles
            .Where(f => !f.Illustration.IsDeleted && duplicateChecksums.Contains(f.Checksum))
            .Include(f => f.Illustration)
                .ThenInclude(i => i.IllustrationTags)
            .Include(f => f.Illustration)
                .ThenInclude(i => i.IllustrationAuthors)
            .ToListAsync(cancellationToken);

        var preferredPrefix = string.IsNullOrWhiteSpace(request.PreferredPathPrefix)
            ? null
            : request.PreferredPathPrefix.Trim().Replace('\\', '/');

        var filesToDeletePhysically = new List<(string? RedundantPath, string? KeptPath)>();
        var redundantThumbnails = new HashSet<string>(StringComparer.Ordinal);
        var affectedIllustrationIds = new HashSet<Guid>();
        var removedFileIds = new HashSet<Guid>();
        var now = DateTimeOffset.UtcNow;

        foreach (var group in files.GroupBy(f => f.Checksum))
        {
            var groupFiles = group.ToList();
            if (groupFiles.Count <= 1) continue;

            var keptFile = SelectFileToKeep(groupFiles, strategy, request.KeepFileId, preferredPrefix);
            if (keptFile is null)
            {
                if (strategy == "keep-file")
                {
                    throw new ArgumentException("The specified keepFileId does not belong to the target duplicate group.");
                }
                continue;
            }

            var keptIllustration = keptFile.Illustration;
            var keptTagMap = keptIllustration.IllustrationTags.ToDictionary(it => it.TagId);
            var keptAuthorIds = keptIllustration.IllustrationAuthors.Select(ia => ia.AuthorId).ToHashSet();
            var keptRootName = !string.IsNullOrWhiteSpace(keptFile.RootName) ? keptFile.RootName : keptIllustration.Source;
            var keptPhysicalPath = _storagePathResolver.ResolvePhysicalFilePath(
                keptFile.FilePath,
                keptRootName,
                fallbackToOtherRoots: true);

            var redundantFiles = groupFiles.Where(f => f.Id != keptFile.Id).ToList();
            if (redundantFiles.Count == 0) continue;

            result.GroupsProcessed++;

            foreach (var redundant in redundantFiles)
            {
                if (redundant.IllustrationId != keptIllustration.Id)
                {
                    affectedIllustrationIds.Add(redundant.IllustrationId);

                    foreach (var tag in redundant.Illustration.IllustrationTags.Where(it => !it.IsRejected))
                    {
                        if (keptTagMap.TryGetValue(tag.TagId, out var existingJoin))
                        {
                            if (existingJoin.IsRejected && string.Equals(tag.Source, "manual", StringComparison.OrdinalIgnoreCase))
                            {
                                existingJoin.IsRejected = false;
                                existingJoin.Source = "manual";
                                existingJoin.Provider = null;
                                existingJoin.ModelVersion = null;
                                existingJoin.Confidence = null;
                                existingJoin.CreatedAt = now;
                            }
                            continue;
                        }

                        var newJoin = new IllustrationTag
                        {
                            IllustrationId = keptIllustration.Id,
                            TagId = tag.TagId,
                            Source = tag.Source,
                            Provider = tag.Provider,
                            ModelVersion = tag.ModelVersion,
                            Confidence = tag.Confidence,
                            IsRejected = false,
                            CreatedAt = tag.CreatedAt
                        };
                        keptTagMap[tag.TagId] = newJoin;
                        _dbContext.IllustrationTags.Add(newJoin);
                    }

                    foreach (var author in redundant.Illustration.IllustrationAuthors)
                    {
                        if (keptAuthorIds.Add(author.AuthorId))
                        {
                            _dbContext.IllustrationAuthors.Add(new IllustrationAuthor
                            {
                                IllustrationId = keptIllustration.Id,
                                AuthorId = author.AuthorId
                            });
                        }
                    }
                }

                if (request.DeletePhysicalFiles && !redundant.IsMissing)
                {
                    var redundantRootName = !string.IsNullOrWhiteSpace(redundant.RootName)
                        ? redundant.RootName
                        : redundant.Illustration.Source;
                    if (_storagePathResolver.IsRootReadOnly(redundantRootName))
                    {
                        result.PhysicalFilesFailed++;
                    }
                    else
                    {
                        var redundantPhysicalPath = _storagePathResolver.ResolvePhysicalFilePath(
                            redundant.FilePath,
                            redundantRootName,
                            fallbackToOtherRoots: true);
                        filesToDeletePhysically.Add((redundantPhysicalPath, keptPhysicalPath));
                    }
                }

                if (!string.IsNullOrWhiteSpace(redundant.ThumbnailPath) &&
                    !string.Equals(redundant.ThumbnailPath, keptFile.ThumbnailPath, StringComparison.Ordinal))
                {
                    redundantThumbnails.Add(redundant.ThumbnailPath);
                }

                _dbContext.IllustrationFiles.Remove(redundant);
                removedFileIds.Add(redundant.Id);
                result.FilesRemoved++;
                result.ReclaimedBytes += redundant.FileSizeBytes;
            }

            keptIllustration.UpdatedAt = now;
        }

        if (affectedIllustrationIds.Count > 0)
        {
            var remainingCounts = await _dbContext.IllustrationFiles
                .Where(f => affectedIllustrationIds.Contains(f.IllustrationId) && !removedFileIds.Contains(f.Id))
                .GroupBy(f => f.IllustrationId)
                .Select(g => new { IllustrationId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.IllustrationId, x => x.Count, cancellationToken);

            var affectedIllustrations = await _dbContext.Illustrations
                .Where(i => affectedIllustrationIds.Contains(i.Id) && !i.IsDeleted)
                .ToListAsync(cancellationToken);

            foreach (var illustration in affectedIllustrations)
            {
                if (!remainingCounts.TryGetValue(illustration.Id, out var count) || count == 0)
                {
                    illustration.IsDeleted = true;
                    illustration.DeletedAt = now;
                    illustration.DeletedBy = "duplicate-cleanup";
                    illustration.UpdatedAt = now;
                    result.EmptyIllustrationsTrashed++;
                }
            }
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        foreach (var relThumb in redundantThumbnails)
        {
            try
            {
                var phys = _thumbnailPathService.GetPhysicalPath(relThumb);
                if (File.Exists(phys))
                {
                    File.Delete(phys);
                }
            }
            catch
            {
                // Best-effort redundant thumbnail cleanup
            }
        }

        if (request.DeletePhysicalFiles && filesToDeletePhysically.Count > 0)
        {
            var pathComparer = OperatingSystem.IsLinux()
                ? StringComparer.Ordinal
                : StringComparer.OrdinalIgnoreCase;
            var pathComparison = OperatingSystem.IsLinux()
                ? StringComparison.Ordinal
                : StringComparison.OrdinalIgnoreCase;

            var deletedPaths = new HashSet<string>(pathComparer);

            foreach (var (redundantPath, keptPath) in filesToDeletePhysically)
            {
                if (string.IsNullOrWhiteSpace(redundantPath))
                {
                    result.PhysicalFilesFailed++;
                    continue;
                }

                var fullRedundant = Path.GetFullPath(redundantPath);
                if (!string.IsNullOrWhiteSpace(keptPath) &&
                    string.Equals(fullRedundant, Path.GetFullPath(keptPath), pathComparison))
                {
                    // Never delete the physical file if it resolves to the exact same path as the kept file.
                    continue;
                }

                if (!deletedPaths.Add(fullRedundant))
                {
                    continue;
                }

                try
                {
                    if (File.Exists(fullRedundant))
                    {
                        File.Delete(fullRedundant);
                        result.PhysicalFilesDeleted++;
                    }
                    else
                    {
                        result.PhysicalFilesFailed++;
                    }
                }
                catch
                {
                    result.PhysicalFilesFailed++;
                }
            }
        }

        await RefreshChecksumsAsync(duplicateChecksums, cancellationToken);
        return result;
    }

    private static IllustrationFile? SelectFileToKeep(
        List<IllustrationFile> files,
        string strategy,
        Guid? keepFileId,
        string? preferredPrefix)
    {
        if (strategy == "keep-file")
        {
            return files.FirstOrDefault(f => f.Id == keepFileId);
        }

        IOrderedEnumerable<IllustrationFile> ordered = files
            .OrderBy(f => f.IsMissing)
            .ThenByDescending(f => !string.IsNullOrEmpty(preferredPrefix) &&
                f.FilePath.Replace('\\', '/').Contains(preferredPrefix, StringComparison.OrdinalIgnoreCase));

        ordered = strategy switch
        {
            "latest" => ordered.ThenByDescending(f => f.LastModified),
            "shortest-path" => ordered.ThenBy(f => f.FilePath.Length),
            "longest-path" => ordered.ThenByDescending(f => f.FilePath.Length),
            _ => ordered.ThenBy(f => f.LastModified) // "earliest"
        };

        return ordered
            .ThenBy(f => f.LastModified)
            .ThenBy(f => f.FilePath, StringComparer.OrdinalIgnoreCase)
            .ThenBy(f => f.Id)
            .FirstOrDefault();
    }
}
