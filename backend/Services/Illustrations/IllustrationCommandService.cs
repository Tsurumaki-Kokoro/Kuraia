using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kuraia.Backend.Application.Illustrations;
using Kuraia.Backend.Domain;
using Kuraia.Backend.Infrastructure.Persistence;
using Kuraia.Backend.Services.Duplicates;
using Kuraia.Backend.Services.Paths;
using Microsoft.EntityFrameworkCore;

namespace Kuraia.Backend.Services.Illustrations;

public class IllustrationCommandService : IIllustrationCommandService
{
    private readonly AppDbContext _dbContext;
    private readonly IThumbnailPathService _thumbnailPathService;
    private readonly IStoragePathResolver _storagePathResolver;
    private readonly IDuplicateService _duplicateService;

    public IllustrationCommandService(
        AppDbContext dbContext,
        IThumbnailPathService thumbnailPathService,
        IStoragePathResolver storagePathResolver,
        IDuplicateService duplicateService)
    {
        _dbContext = dbContext;
        _thumbnailPathService = thumbnailPathService;
        _storagePathResolver = storagePathResolver;
        _duplicateService = duplicateService;
    }

    public async Task<bool> SoftDeleteIllustrationAsync(Guid id, string? deletedBy, CancellationToken cancellationToken = default)
    {
        var illustration = await _dbContext.Illustrations.FindAsync(new object[] { id }, cancellationToken);
        if (illustration == null) return false;

        if (illustration.IsDeleted) return true;

        illustration.IsDeleted = true;
        illustration.DeletedAt = DateTimeOffset.UtcNow;
        illustration.DeletedBy = deletedBy;

        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> RestoreIllustrationAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var illustration = await _dbContext.Illustrations.FindAsync(new object[] { id }, cancellationToken);
        if (illustration == null) return false;

        if (!illustration.IsDeleted) return true;

        illustration.IsDeleted = false;
        illustration.DeletedAt = null;
        illustration.DeletedBy = null;

        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<IllustrationDetailDto?> UpdateIllustrationAsync(Guid id, UpdateIllustrationRequest request, CancellationToken cancellationToken = default)
    {
        var illustration = await _dbContext.Illustrations.FindAsync(new object[] { id }, cancellationToken);
        if (illustration == null) return null;

        if (request.Title != null)
            illustration.Title = request.Title;

        if (request.Description != null)
            illustration.Description = request.Description;

        if (request.IsFavorite.HasValue)
            illustration.IsFavorite = request.IsFavorite.Value;

        illustration.UpdatedAt = DateTimeOffset.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        return await _dbContext.Illustrations
            .Where(i => i.Id == id)
            .Select(i => new IllustrationDetailDto
            {
                Id = i.Id,
                Title = i.Title,
                Description = i.Description,
                CreatedAt = i.CreatedAt,
                UpdatedAt = i.UpdatedAt,
                IsFavorite = i.IsFavorite,
                Rating = i.Rating,
                AutoTaggedAt = i.AutoTaggedAt,
                IsDeleted = i.IsDeleted,
                DeletedAt = i.DeletedAt,
                DeletedBy = i.DeletedBy,
                Files = i.Files
                    .OrderBy(f => f.LastModified)
                    .Select(f => new IllustrationFileSummaryDto
                    {
                        Id = f.Id,
                        RootName = f.RootName,
                        FilePath = f.FilePath,
                        FileName = f.FileName,
                        ThumbnailPath = f.ThumbnailPath,
                        Width = f.Width,
                        Height = f.Height,
                        AspectRatio = f.AspectRatio,
                        FileSizeBytes = f.FileSizeBytes,
                        FileExtension = f.FileExtension,
                        IsMissing = f.IsMissing
                    })
                    .ToList(),
                Tags = i.IllustrationTags
                    .Where(it => !it.IsRejected)
                    .Select(it => new IllustrationTagDto
                    {
                        Id = it.TagId,
                        Name = it.Tag.Name,
                        Category = it.Tag.Category,
                        Source = it.Source,
                        Confidence = it.Confidence,
                        DisplayNamesJson = it.Tag.DisplayNamesJson
                    })
                    .ToList(),
                Authors = i.IllustrationAuthors
                    .Select(ia => new IllustrationAuthorDto
                    {
                        Id = ia.AuthorId,
                        Name = ia.Author.Name,
                        AvatarPath = ia.Author.AvatarPath
                    })
                    .ToList(),
                ExternalSources = i.ExternalSources
                    .OrderBy(s => s.Platform)
                    .Select(s => new IllustrationExternalSourceDto
                    {
                        Id = s.Id,
                        Platform = s.Platform,
                        ExternalId = s.ExternalId,
                        PageIndex = s.PageIndex,
                        SourceUrl = s.SourceUrl,
                        OriginalTitle = s.OriginalTitle,
                        OriginalCaption = s.OriginalCaption,
                        PublishedAt = s.PublishedAt,
                        XRestrict = s.XRestrict,
                        SyncStatus = s.SyncStatus,
                        SyncedAt = s.SyncedAt
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<bool> AddTagAsync(Guid illustrationId, Guid tagId, CancellationToken cancellationToken = default)
    {
        var illustrationExists = await _dbContext.Illustrations.AnyAsync(i => i.Id == illustrationId, cancellationToken);
        var tagExists = await _dbContext.Tags.AnyAsync(t => t.Id == tagId, cancellationToken);
        if (!illustrationExists || !tagExists) return false;

        var existing = await _dbContext.IllustrationTags
            .FirstOrDefaultAsync(it => it.IllustrationId == illustrationId && it.TagId == tagId, cancellationToken);

        if (existing != null)
        {
            if (!existing.IsRejected)
            {
                return true;
            }

            existing.IsRejected = false;
            existing.Source = "manual";
            existing.Provider = null;
            existing.ModelVersion = null;
            existing.Confidence = null;
            existing.CreatedAt = DateTimeOffset.UtcNow;
            await _dbContext.SaveChangesAsync(cancellationToken);
            return true;
        }

        _dbContext.IllustrationTags.Add(new IllustrationTag
        {
            IllustrationId = illustrationId,
            TagId = tagId,
            Source = "manual",
            IsRejected = false,
            CreatedAt = DateTimeOffset.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> RemoveTagAsync(Guid illustrationId, Guid tagId, CancellationToken cancellationToken = default)
    {
        var join = await _dbContext.IllustrationTags
            .FirstOrDefaultAsync(it => it.IllustrationId == illustrationId && it.TagId == tagId, cancellationToken);

        if (join == null) return true;

        if (!string.Equals(join.Source, "manual", StringComparison.OrdinalIgnoreCase))
        {
            if (join.IsRejected) return true;
            join.IsRejected = true;
        }
        else
        {
            _dbContext.IllustrationTags.Remove(join);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> AddAuthorAsync(Guid illustrationId, Guid authorId, CancellationToken cancellationToken = default)
    {
        var illustrationExists = await _dbContext.Illustrations.AnyAsync(i => i.Id == illustrationId, cancellationToken);
        var authorExists = await _dbContext.Authors.AnyAsync(a => a.Id == authorId, cancellationToken);
        if (!illustrationExists || !authorExists) return false;

        var existing = await _dbContext.IllustrationAuthors
            .AnyAsync(ia => ia.IllustrationId == illustrationId && ia.AuthorId == authorId, cancellationToken);

        if (existing) return true;

        _dbContext.IllustrationAuthors.Add(new IllustrationAuthor
        {
            IllustrationId = illustrationId,
            AuthorId = authorId
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> RemoveAuthorAsync(Guid illustrationId, Guid authorId, CancellationToken cancellationToken = default)
    {
        var join = await _dbContext.IllustrationAuthors
            .FirstOrDefaultAsync(ia => ia.IllustrationId == illustrationId && ia.AuthorId == authorId, cancellationToken);

        if (join == null) return true;

        _dbContext.IllustrationAuthors.Remove(join);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<(HardDeleteIllustrationResult Status, HardDeleteIllustrationSummaryDto Summary)> HardDeleteIllustrationAsync(
        Guid id,
        bool deletePhysicalFiles = false,
        CancellationToken cancellationToken = default)
    {
        var illustration = await _dbContext.Illustrations
            .Include(i => i.Files)
            .FirstOrDefaultAsync(i => i.Id == id, cancellationToken);

        if (illustration == null)
        {
            return (HardDeleteIllustrationResult.NotFound, new HardDeleteIllustrationSummaryDto { NotFound = 1 });
        }

        if (!illustration.IsDeleted)
        {
            return (HardDeleteIllustrationResult.Active, new HardDeleteIllustrationSummaryDto { SkippedActive = 1 });
        }

        var summary = new HardDeleteIllustrationSummaryDto();
        await HardDeleteEntitiesAsync(new List<Illustration> { illustration }, deletePhysicalFiles, summary, cancellationToken);
        return (HardDeleteIllustrationResult.Deleted, summary);
    }

    public async Task<HardDeleteIllustrationSummaryDto> BulkHardDeleteIllustrationsAsync(
        BulkHardDeleteRequest request,
        CancellationToken cancellationToken = default)
    {
        var ids = request.IllustrationIds.Distinct().ToList();
        var summary = new HardDeleteIllustrationSummaryDto();
        if (ids.Count == 0)
        {
            return summary;
        }

        var found = await _dbContext.Illustrations
            .Include(i => i.Files)
            .Where(i => ids.Contains(i.Id))
            .ToListAsync(cancellationToken);

        summary.NotFound = ids.Count - found.Count;
        var trashed = found.Where(i => i.IsDeleted).ToList();
        summary.SkippedActive = found.Count - trashed.Count;

        if (trashed.Count > 0)
        {
            await HardDeleteEntitiesAsync(trashed, request.DeletePhysicalFiles, summary, cancellationToken);
        }

        return summary;
    }

    private async Task HardDeleteEntitiesAsync(
        List<Illustration> trashedIllustrations,
        bool deletePhysicalFiles,
        HardDeleteIllustrationSummaryDto summary,
        CancellationToken cancellationToken)
    {
        var thumbnailPaths = trashedIllustrations
            .SelectMany(i => i.Files)
            .Where(f => !string.IsNullOrWhiteSpace(f.ThumbnailPath))
            .Select(f => f.ThumbnailPath!)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var affectedChecksums = trashedIllustrations
            .SelectMany(i => i.Files)
            .Where(f => !string.IsNullOrWhiteSpace(f.Checksum))
            .Select(f => f.Checksum)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var physicalCandidates = new List<(string? PhysicalPath, bool IsMissing)>();
        if (deletePhysicalFiles)
        {
            foreach (var illustration in trashedIllustrations)
            {
                foreach (var file in illustration.Files)
                {
                    var rootName = !string.IsNullOrWhiteSpace(file.RootName) ? file.RootName : illustration.Source;
                    if (_storagePathResolver.IsRootReadOnly(rootName))
                    {
                        summary.PhysicalFilesSkippedReadOnly++;
                        continue;
                    }

                    var physicalPath = _storagePathResolver.ResolvePhysicalFilePath(
                        file.FilePath,
                        rootName,
                        fallbackToOtherRoots: false);
                    physicalCandidates.Add((physicalPath, file.IsMissing));
                }
            }
        }

        _dbContext.Illustrations.RemoveRange(trashedIllustrations);
        await _dbContext.SaveChangesAsync(cancellationToken);
        summary.DeletedIllustrations = trashedIllustrations.Count;

        foreach (var relPath in thumbnailPaths)
        {
            try
            {
                var physicalPath = _thumbnailPathService.GetPhysicalPath(relPath);
                if (File.Exists(physicalPath))
                {
                    File.Delete(physicalPath);
                    summary.DeletedThumbnails++;
                }
            }
            catch
            {
                // fail-silent
            }
        }

        if (deletePhysicalFiles && physicalCandidates.Count > 0)
        {
            var pathComparer = OperatingSystem.IsLinux()
                ? StringComparer.Ordinal
                : StringComparer.OrdinalIgnoreCase;
            var deletedPaths = new HashSet<string>(pathComparer);

            foreach (var (physicalPath, isMissing) in physicalCandidates)
            {
                if (string.IsNullOrWhiteSpace(physicalPath))
                {
                    if (!isMissing)
                    {
                        summary.PhysicalFilesFailed++;
                    }
                    continue;
                }

                var fullPath = Path.GetFullPath(physicalPath);
                if (!deletedPaths.Add(fullPath))
                {
                    continue;
                }

                try
                {
                    if (File.Exists(fullPath))
                    {
                        File.Delete(fullPath);
                        summary.PhysicalFilesDeleted++;
                    }
                    else if (!isMissing)
                    {
                        summary.PhysicalFilesFailed++;
                    }
                }
                catch
                {
                    summary.PhysicalFilesFailed++;
                }
            }
        }

        if (affectedChecksums.Count > 0)
        {
            await _duplicateService.RefreshChecksumsAsync(affectedChecksums, cancellationToken);
        }
    }

    public async Task<BulkIllustrationResult> BulkUpdateIllustrationsAsync(
        BulkIllustrationRequest request,
        string? deletedBy,
        CancellationToken cancellationToken = default)
    {
        var ids = request.IllustrationIds.Distinct().ToList();
        var result = new BulkIllustrationResult
        {
            Requested = ids.Count
        };

        if (ids.Count == 0)
        {
            return result;
        }

        var illustrations = await _dbContext.Illustrations
            .Where(i => ids.Contains(i.Id))
            .ToListAsync(cancellationToken);

        result.NotFound = ids.Count - illustrations.Count;
        var now = DateTimeOffset.UtcNow;
        var action = request.Action.Trim().ToLowerInvariant();

        switch (action)
        {
            case "favorite":
            case "unfavorite":
            {
                var isFavorite = action == "favorite";
                foreach (var illustration in illustrations)
                {
                    if (illustration.IsFavorite == isFavorite) continue;
                    illustration.IsFavorite = isFavorite;
                    illustration.UpdatedAt = now;
                    result.Affected++;
                }
                break;
            }

            case "trash":
            {
                foreach (var illustration in illustrations.Where(i => !i.IsDeleted))
                {
                    illustration.IsDeleted = true;
                    illustration.DeletedAt = now;
                    illustration.DeletedBy = deletedBy;
                    illustration.UpdatedAt = now;
                    result.Affected++;
                }
                break;
            }

            case "restore":
            {
                foreach (var illustration in illustrations.Where(i => i.IsDeleted))
                {
                    illustration.IsDeleted = false;
                    illustration.DeletedAt = null;
                    illustration.DeletedBy = null;
                    illustration.UpdatedAt = now;
                    result.Affected++;
                }
                break;
            }

            case "add-tags":
            case "remove-tags":
            {
                var tagIds = request.TagIds?.Distinct().ToList() ?? new List<Guid>();
                if (tagIds.Count == 0) break;

                var validTagIds = await _dbContext.Tags
                    .Where(t => tagIds.Contains(t.Id))
                    .Select(t => t.Id)
                    .ToListAsync(cancellationToken);

                if (action == "add-tags")
                {
                    var existing = await _dbContext.IllustrationTags
                        .Where(it => ids.Contains(it.IllustrationId) && validTagIds.Contains(it.TagId))
                        .ToListAsync(cancellationToken);

                    var existingMap = existing.ToDictionary(it => (it.IllustrationId, it.TagId));

                    foreach (var illustration in illustrations)
                    {
                        var changed = false;
                        foreach (var tagId in validTagIds)
                        {
                            if (existingMap.TryGetValue((illustration.Id, tagId), out var join))
                            {
                                if (!join.IsRejected) continue;
                                join.IsRejected = false;
                                join.Source = "manual";
                                join.Provider = null;
                                join.ModelVersion = null;
                                join.Confidence = null;
                                join.CreatedAt = now;
                                changed = true;
                                continue;
                            }

                            _dbContext.IllustrationTags.Add(new IllustrationTag
                            {
                                IllustrationId = illustration.Id,
                                TagId = tagId,
                                Source = "manual",
                                IsRejected = false,
                                CreatedAt = now
                            });
                            changed = true;
                        }

                        if (!changed) continue;
                        illustration.UpdatedAt = now;
                        result.Affected++;
                    }
                }
                else
                {
                    var joins = await _dbContext.IllustrationTags
                        .Where(it => ids.Contains(it.IllustrationId) && validTagIds.Contains(it.TagId) && !it.IsRejected)
                        .ToListAsync(cancellationToken);

                    var affectedIds = new HashSet<Guid>();
                    foreach (var join in joins)
                    {
                        affectedIds.Add(join.IllustrationId);
                        if (!string.Equals(join.Source, "manual", StringComparison.OrdinalIgnoreCase))
                        {
                            join.IsRejected = true;
                        }
                        else
                        {
                            _dbContext.IllustrationTags.Remove(join);
                        }
                    }

                    foreach (var illustration in illustrations.Where(i => affectedIds.Contains(i.Id)))
                    {
                        illustration.UpdatedAt = now;
                    }
                    result.Affected = affectedIds.Count;
                }
                break;
            }

            case "add-authors":
            case "remove-authors":
            {
                var authorIds = request.AuthorIds?.Distinct().ToList() ?? new List<Guid>();
                if (authorIds.Count == 0) break;

                var validAuthorIds = await _dbContext.Authors
                    .Where(a => authorIds.Contains(a.Id))
                    .Select(a => a.Id)
                    .ToListAsync(cancellationToken);

                if (action == "add-authors")
                {
                    var existing = await _dbContext.IllustrationAuthors
                        .Where(ia => ids.Contains(ia.IllustrationId) && validAuthorIds.Contains(ia.AuthorId))
                        .Select(ia => new { ia.IllustrationId, ia.AuthorId })
                        .ToListAsync(cancellationToken);

                    var existingSet = existing
                        .Select(ia => (ia.IllustrationId, ia.AuthorId))
                        .ToHashSet();

                    foreach (var illustration in illustrations)
                    {
                        var changed = false;
                        foreach (var authorId in validAuthorIds)
                        {
                            if (existingSet.Contains((illustration.Id, authorId))) continue;
                            _dbContext.IllustrationAuthors.Add(new IllustrationAuthor
                            {
                                IllustrationId = illustration.Id,
                                AuthorId = authorId
                            });
                            changed = true;
                        }

                        if (!changed) continue;
                        illustration.UpdatedAt = now;
                        result.Affected++;
                    }
                }
                else
                {
                    var joins = await _dbContext.IllustrationAuthors
                        .Where(ia => ids.Contains(ia.IllustrationId) && validAuthorIds.Contains(ia.AuthorId))
                        .ToListAsync(cancellationToken);

                    var affectedIds = joins.Select(ia => ia.IllustrationId).Distinct().ToHashSet();
                    _dbContext.IllustrationAuthors.RemoveRange(joins);
                    foreach (var illustration in illustrations.Where(i => affectedIds.Contains(i.Id)))
                    {
                        illustration.UpdatedAt = now;
                    }
                    result.Affected = affectedIds.Count;
                }
                break;
            }

            default:
                throw new ArgumentException($"Unsupported bulk action: {request.Action}", nameof(request));
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return result;
    }
}
