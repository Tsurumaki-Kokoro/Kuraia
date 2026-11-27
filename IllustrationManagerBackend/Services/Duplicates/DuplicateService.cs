using IllustrationManagerBackend.Application.Duplicates;
using IllustrationManagerBackend.Domain;
using IllustrationManagerBackend.Infrastructure.Persistence;
using IllustrationManagerBackend.Services.Paths;
using Microsoft.EntityFrameworkCore;

namespace IllustrationManagerBackend.Services.Duplicates;

public class DuplicateService : IDuplicateService
{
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

    public DuplicateService(
        AppDbContext dbContext,
        IStoragePathResolver storagePathResolver)
    {
        _dbContext = dbContext;
        _storagePathResolver = storagePathResolver;
    }

    public async Task<List<DuplicateGroupDto>> GetDuplicateGroupsAsync(CancellationToken cancellationToken = default)
    {
        var duplicateChecksums = await _dbContext.IllustrationFiles
            .Where(f => !f.Illustration.IsDeleted)
            .GroupBy(f => f.Checksum)
            .Where(g => g.Count() > 1)
            .OrderByDescending(g => g.Count())
            .Select(g => g.Key)
            .ToListAsync(cancellationToken);

        if (duplicateChecksums.Count == 0)
            return new List<DuplicateGroupDto>();

        var files = await _dbContext.IllustrationFiles
            .AsNoTracking()
            .Where(f => !f.Illustration.IsDeleted && duplicateChecksums.Contains(f.Checksum))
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

        var groups = files
            .GroupBy(f => f.Checksum)
            .Select(g => new DuplicateGroupDto
            {
                Checksum = g.Key,
                Count = g.Count(),
                TotalSizeBytes = g.Sum(f => f.FileSizeBytes),
                Files = g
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
            })
            .OrderByDescending(g => g.Count)
            .ThenByDescending(g => g.TotalSizeBytes)
            .ToList();

        return groups;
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
