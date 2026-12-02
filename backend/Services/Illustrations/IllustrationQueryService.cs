using Kuraia.Backend.Application.Illustrations;
using Kuraia.Backend.Domain;
using Kuraia.Backend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kuraia.Backend.Services.Illustrations;

public class IllustrationQueryService : IIllustrationQueryService
{
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 100;

    private readonly AppDbContext _dbContext;

    public IllustrationQueryService(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PagedResult<IllustrationListItemDto>> GetIllustrationsAsync(
        IllustrationQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        var page = query.Page <= 0 ? 1 : query.Page;
        var pageSize = query.PageSize <= 0 ? DefaultPageSize : Math.Min(query.PageSize, MaxPageSize);

        var illustrations = await ApplyFiltersAsync(
            _dbContext.Illustrations.AsQueryable(),
            query,
            cancellationToken);

        // Sorting - rely on provider mapping for DateTimeOffset
        var sortBy = (query.SortBy ?? "createdAt").ToLowerInvariant();
        var sortDirection = (query.SortDirection ?? "desc").ToLowerInvariant();

        illustrations = (sortBy, sortDirection) switch
        {
            ("createdat", "asc") => illustrations.OrderBy(i => i.CreatedAt),
            ("createdat", _) => illustrations.OrderByDescending(i => i.CreatedAt),
            ("updatedat", "asc") => illustrations.OrderBy(i => i.UpdatedAt),
            ("updatedat", _) => illustrations.OrderByDescending(i => i.UpdatedAt),
            ("title", "asc") => illustrations.OrderBy(i => i.Title),
            ("title", _) => illustrations.OrderByDescending(i => i.Title),
            ("isfavorite", "asc") => illustrations
                .OrderBy(i => i.IsFavorite)
                .ThenByDescending(i => i.CreatedAt),
            ("isfavorite", _) => illustrations
                .OrderByDescending(i => i.IsFavorite)
                .ThenByDescending(i => i.CreatedAt),
            _ => illustrations.OrderByDescending(i => i.CreatedAt)
        };

        // Total count
        var totalItems = await illustrations.LongCountAsync(cancellationToken);
        var totalPages = totalItems == 0
            ? 0
            : (int)Math.Ceiling(totalItems / (double)pageSize);

        var skip = (page - 1) * pageSize;

        var items = await illustrations
            .Skip(skip)
            .Take(pageSize)
            .Select(i => new IllustrationListItemDto
            {
                Id = i.Id,
                Title = i.Title,
                Description = i.Description,
                CreatedAt = i.CreatedAt,
                UpdatedAt = i.UpdatedAt,
                DeletedAt = i.DeletedAt,
                IsFavorite = i.IsFavorite,
                Rating = i.Rating,
                AutoTaggedAt = i.AutoTaggedAt,
                MainFile = i.Files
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
                    .FirstOrDefault(),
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
                    .ToList()
            })
            .ToListAsync(cancellationToken);

        return new PagedResult<IllustrationListItemDto>
        {
            Page = page,
            PageSize = pageSize,
            TotalItems = totalItems,
            TotalPages = totalPages,
            Items = items
        };
    }

    public async Task<PagedResult<IllustrationTimelineResultDto>> GetIllustrationsTimelineAsync(
        IllustrationQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        var page = 1; // timeline 不再使用 page/pageSize，全部由时间游标控制
        var pageSize = int.MaxValue;

        var illustrations = await ApplyFiltersAsync(
            _dbContext.Illustrations.AsQueryable(),
            query,
            cancellationToken);

        // 先按创建时间倒序排序（最新在前）
        illustrations = illustrations.OrderByDescending(i => i.CreatedAt);

        // 如果没有指定 FromYear/FromMonth，则默认使用当前年月
        var baseTime = DateTimeOffset.UtcNow;
        var targetYear = query.FromYear ?? baseTime.Year;
        var targetMonth = query.FromMonth ?? baseTime.Month;

        // 只查询指定年-月内的数据
        var monthStart = new DateTimeOffset(targetYear, targetMonth, 1, 0, 0, 0, TimeSpan.Zero);
        var nextMonthStart = monthStart.AddMonths(1);

        illustrations = illustrations.Where(i => i.CreatedAt >= monthStart && i.CreatedAt < nextMonthStart);

        var pageItems = await illustrations
            .Select(i => new TimelineProjection
            {
                Id = i.Id,
                IsFavorite = i.IsFavorite,
                CreatedAt = i.CreatedAt,
                Tags = i.IllustrationTags
                    .Where(it => !it.IsRejected)
                    .Select(it => new TimelineTagProjection
                    {
                        TagId = it.TagId,
                        Name = it.Tag.Name,
                        Category = it.Tag.Category,
                        Source = it.Source,
                        Confidence = it.Confidence,
                        DisplayNamesJson = it.Tag.DisplayNamesJson
                    })
                    .ToList(),
                MainFile = i.Files
                    .OrderBy(f => f.LastModified)
                    .Select(f => new TimelineFileProjection
                    {
                        Id = f.Id,
                        Width = f.Width,
                        Height = f.Height,
                        AspectRatio = f.AspectRatio
                    })
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        var timelineResult = await BuildTimelineResultAsync(pageItems, cancellationToken);

        return new PagedResult<IllustrationTimelineResultDto>
        {
            Page = page,
            PageSize = pageSize,
            TotalItems = pageItems.Count,
            TotalPages = 1,
            Items = new List<IllustrationTimelineResultDto> { timelineResult }
        };
    }

    public async Task<IllustrationTimelineWindowDto> GetIllustrationsTimelineWindowAsync(
        IllustrationQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        var limit = Math.Clamp(query.Limit ?? 120, 20, 300);
        var isNewer = string.Equals(query.Direction, "newer", StringComparison.OrdinalIgnoreCase);

        var baseQuery = await ApplyFiltersAsync(
            _dbContext.Illustrations.AsNoTracking(),
            query,
            cancellationToken);

        IQueryable<Illustration> orderedQuery;
        var hasExplicitCursor = query.CursorCreatedAt.HasValue;
        var anchorYear = query.CursorYear ?? query.FromYear;
        var anchorMonth = query.CursorMonth ?? query.FromMonth;
        var hasMonthAnchor = !hasExplicitCursor && anchorYear.HasValue && anchorMonth.HasValue;

        if (hasExplicitCursor)
        {
            var cursorCreatedAt = query.CursorCreatedAt!.Value;
            if (isNewer)
            {
                if (query.CursorId.HasValue)
                {
                    var cursorId = query.CursorId.Value;
                    orderedQuery = baseQuery
                        .Where(i => i.CreatedAt > cursorCreatedAt || (i.CreatedAt == cursorCreatedAt && i.Id.CompareTo(cursorId) > 0))
                        .OrderBy(i => i.CreatedAt)
                        .ThenBy(i => i.Id);
                }
                else
                {
                    orderedQuery = baseQuery
                        .Where(i => i.CreatedAt > cursorCreatedAt)
                        .OrderBy(i => i.CreatedAt)
                        .ThenBy(i => i.Id);
                }
            }
            else
            {
                if (query.CursorId.HasValue)
                {
                    var cursorId = query.CursorId.Value;
                    orderedQuery = baseQuery
                        .Where(i => i.CreatedAt < cursorCreatedAt || (i.CreatedAt == cursorCreatedAt && i.Id.CompareTo(cursorId) < 0))
                        .OrderByDescending(i => i.CreatedAt)
                        .ThenByDescending(i => i.Id);
                }
                else
                {
                    orderedQuery = baseQuery
                        .Where(i => i.CreatedAt < cursorCreatedAt)
                        .OrderByDescending(i => i.CreatedAt)
                        .ThenByDescending(i => i.Id);
                }
            }
        }
        else if (hasMonthAnchor)
        {
            var anchorEnd = GetMonthStart(anchorYear!.Value, anchorMonth!.Value).AddMonths(1);
            orderedQuery = baseQuery
                .Where(i => i.CreatedAt < anchorEnd)
                .OrderByDescending(i => i.CreatedAt)
                .ThenByDescending(i => i.Id);
        }
        else
        {
            orderedQuery = baseQuery
                .OrderByDescending(i => i.CreatedAt)
                .ThenByDescending(i => i.Id);
        }

        // Phase 1: fetch lightweight (Id, CreatedAt) candidates and align to natural day boundaries
        var candidates = await orderedQuery
            .Select(i => new TimelineCandidate(i.Id, i.CreatedAt))
            .Take(limit + 31)
            .ToListAsync(cancellationToken);

        if (candidates.Count == 0)
        {
            return new IllustrationTimelineWindowDto();
        }

        List<TimelineCandidate> selected;
        bool hasMoreInDirection;

        if (candidates.Count <= limit)
        {
            selected = candidates;
            hasMoreInDirection = false;
        }
        else
        {
            hasMoreInDirection = true;
            var boundaryDay = candidates[limit - 1].CreatedAt.UtcDateTime.Date;
            var firstAfterBoundary = candidates.FindIndex(limit, c => c.CreatedAt.UtcDateTime.Date != boundaryDay);

            if (firstAfterBoundary > 0 && firstAfterBoundary <= limit + 25)
            {
                selected = candidates.Take(firstAfterBoundary).ToList();
                hasMoreInDirection = firstAfterBoundary < candidates.Count;
            }
            else
            {
                var firstOfBoundary = candidates.FindIndex(c => c.CreatedAt.UtcDateTime.Date == boundaryDay);
                if (firstOfBoundary >= limit / 2)
                {
                    selected = candidates.Take(firstOfBoundary).ToList();
                    hasMoreInDirection = true;
                }
                else
                {
                    // Mega-day with more than `limit` items: slice within the day
                    selected = candidates.Take(limit).ToList();
                    hasMoreInDirection = true;
                }
            }
        }

        var selectedIds = selected.Select(c => c.Id).ToList();

        // Phase 2: fetch full timeline projections only for the selected IDs
        var pageItems = await baseQuery
            .Where(i => selectedIds.Contains(i.Id))
            .OrderByDescending(i => i.CreatedAt)
            .ThenByDescending(i => i.Id)
            .Select(i => new TimelineProjection
            {
                Id = i.Id,
                IsFavorite = i.IsFavorite,
                CreatedAt = i.CreatedAt,
                Tags = i.IllustrationTags
                    .Where(it => !it.IsRejected)
                    .Select(it => new TimelineTagProjection
                    {
                        TagId = it.TagId,
                        Name = it.Tag.Name,
                        Category = it.Tag.Category,
                        Source = it.Source,
                        Confidence = it.Confidence,
                        DisplayNamesJson = it.Tag.DisplayNamesJson
                    })
                    .ToList(),
                MainFile = i.Files
                    .OrderBy(f => f.LastModified)
                    .Select(f => new TimelineFileProjection
                    {
                        Id = f.Id,
                        Width = f.Width,
                        Height = f.Height,
                        AspectRatio = f.AspectRatio
                    })
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        if (pageItems.Count == 0)
        {
            return new IllustrationTimelineWindowDto();
        }

        var timelineResult = await BuildTimelineResultAsync(pageItems, cancellationToken);

        var months = pageItems
            .GroupBy(p => new { p.CreatedAt.Year, p.CreatedAt.Month })
            .OrderByDescending(g => g.Key.Year)
            .ThenByDescending(g => g.Key.Month)
            .Select(g => new IllustrationTimelineWindowMonthDto
            {
                Year = g.Key.Year,
                Month = g.Key.Month,
                Count = g.Count()
            })
            .ToList();

        var newestItem = pageItems[0];
        var oldestItem = pageItems[^1];

        bool hasOlder;
        bool hasNewer;

        if (isNewer)
        {
            hasNewer = hasMoreInDirection;
            hasOlder = await baseQuery.AnyAsync(
                i => i.CreatedAt < oldestItem.CreatedAt || (i.CreatedAt == oldestItem.CreatedAt && i.Id.CompareTo(oldestItem.Id) < 0),
                cancellationToken);
        }
        else
        {
            hasOlder = hasMoreInDirection;
            hasNewer = (hasExplicitCursor || hasMonthAnchor) && await baseQuery.AnyAsync(
                i => i.CreatedAt > newestItem.CreatedAt || (i.CreatedAt == newestItem.CreatedAt && i.Id.CompareTo(newestItem.Id) > 0),
                cancellationToken);
        }

        return new IllustrationTimelineWindowDto
        {
            Months = months,
            Result = timelineResult.Result,
            Extra = timelineResult.Extra,
            DuplicateFiles = timelineResult.DuplicateFiles,
            NextCursorYear = hasOlder ? oldestItem.CreatedAt.Year : null,
            NextCursorMonth = hasOlder ? oldestItem.CreatedAt.Month : null,
            HasMore = hasOlder,
            HasOlder = hasOlder,
            OlderCursorCreatedAt = hasOlder ? oldestItem.CreatedAt : null,
            OlderCursorId = hasOlder ? oldestItem.Id : null,
            HasNewer = hasNewer,
            NewerCursorCreatedAt = hasNewer ? newestItem.CreatedAt : null,
            NewerCursorId = hasNewer ? newestItem.Id : null
        };
    }

    public async Task<IllustrationTimelineIndexDto> GetIllustrationsTimelineIndexAsync(
        IllustrationQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        var baseQuery = await ApplyFiltersAsync(
            _dbContext.Illustrations.AsNoTracking(),
            query,
            cancellationToken);

        var monthRows = await baseQuery
            .GroupBy(i => new { i.CreatedAt.Year, i.CreatedAt.Month })
            .Select(g => new
            {
                g.Key.Year,
                g.Key.Month,
                Count = g.Count()
            })
            .OrderByDescending(x => x.Year)
            .ThenByDescending(x => x.Month)
            .ToListAsync(cancellationToken);

        var result = new IllustrationTimelineIndexDto
        {
            TotalItems = monthRows.Sum(r => (long)r.Count)
        };

        var yearGroups = monthRows
            .GroupBy(r => r.Year)
            .OrderByDescending(g => g.Key)
            .ToList();

        foreach (var yearGroup in yearGroups)
        {
            result.Years.Add(new IllustrationTimelineYearIndexDto
            {
                Year = yearGroup.Key,
                Count = yearGroup.Sum(m => m.Count),
                Months = yearGroup
                    .OrderByDescending(m => m.Month)
                    .Select(m => new IllustrationTimelineMonthIndexDto
                    {
                        Month = m.Month,
                        Count = m.Count
                    })
                    .ToList()
            });
        }

        var currentYear = DateTimeOffset.UtcNow.Year;
        var memoryYears = yearGroups
            .Where(g => g.Key < currentYear)
            .Take(6)
            .ToList();

        foreach (var yearGroup in memoryYears)
        {
            var yearStart = new DateTimeOffset(yearGroup.Key, 1, 1, 0, 0, 0, TimeSpan.Zero);
            var nextYearStart = yearStart.AddYears(1);

            var covers = await baseQuery
                .Where(i => i.CreatedAt >= yearStart && i.CreatedAt < nextYearStart)
                .OrderByDescending(i => i.CreatedAt)
                .Select(i => new
                {
                    i.CreatedAt,
                    CoverFileId = i.Files
                        .OrderBy(f => f.LastModified)
                        .Select(f => (Guid?)f.Id)
                        .FirstOrDefault()
                })
                .Take(6)
                .ToListAsync(cancellationToken);

            var coverFileIds = covers
                .Where(c => c.CoverFileId.HasValue)
                .Select(c => c.CoverFileId!.Value)
                .Distinct()
                .Take(3)
                .ToList();

            if (coverFileIds.Count == 0)
            {
                continue;
            }

            var yearsAgo = currentYear - yearGroup.Key;
            result.Memories.Add(new IllustrationTimelineMemoryDto
            {
                Label = yearsAgo == 1 ? "1 year ago" : $"{yearsAgo} years ago",
                Year = yearGroup.Key,
                Date = covers[0].CreatedAt,
                Count = yearGroup.Sum(m => m.Count),
                CoverFileIds = coverFileIds
            });
        }

        return result;
    }

    private async Task<IQueryable<Illustration>> ApplyFiltersAsync(
        IQueryable<Illustration> illustrations,
        IllustrationQueryParameters query,
        CancellationToken cancellationToken)
    {
        if (query.OnlyDeleted)
        {
            illustrations = illustrations.Where(i => i.IsDeleted);
        }
        else if (!query.IncludeDeleted)
        {
            illustrations = illustrations.Where(i => !i.IsDeleted);
        }

        if (query.IsFavorite.HasValue)
        {
            illustrations = illustrations.Where(i => i.IsFavorite == query.IsFavorite.Value);
        }

        var normalizedTagSource = query.TagSource?.Trim().ToLowerInvariant() switch
        {
            "ai" => "ai",
            "pixiv" => "pixiv",
            "manual" => "manual",
            _ => null
        };

        if (normalizedTagSource != null)
        {
            var tagSource = normalizedTagSource;
            illustrations = illustrations.Where(i => i.IllustrationTags.Any(it => !it.IsRejected && it.Source == tagSource));
        }

        if (query.TagIds is { Count: > 0 })
        {
            if (string.Equals(query.TagMatchMode, "all", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var tagId in query.TagIds)
                {
                    var currentTagId = tagId;
                    if (normalizedTagSource != null)
                    {
                        var tagSource = normalizedTagSource;
                        illustrations = illustrations.Where(i => i.IllustrationTags.Any(it => !it.IsRejected && it.TagId == currentTagId && it.Source == tagSource));
                    }
                    else
                    {
                        illustrations = illustrations.Where(i => i.IllustrationTags.Any(it => !it.IsRejected && it.TagId == currentTagId));
                    }
                }
            }
            else
            {
                var tagIds = query.TagIds;
                if (normalizedTagSource != null)
                {
                    var tagSource = normalizedTagSource;
                    illustrations = illustrations.Where(i => i.IllustrationTags.Any(it => !it.IsRejected && tagIds.Contains(it.TagId) && it.Source == tagSource));
                }
                else
                {
                    illustrations = illustrations.Where(i => i.IllustrationTags.Any(it => !it.IsRejected && tagIds.Contains(it.TagId)));
                }
            }
        }

        if (query.ExcludeTagIds is { Count: > 0 })
        {
            var excludeTagIds = query.ExcludeTagIds;
            illustrations = illustrations.Where(i => !i.IllustrationTags.Any(it => !it.IsRejected && excludeTagIds.Contains(it.TagId)));
        }

        if (query.TagNames is { Count: > 0 })
        {
            var tagNames = query.TagNames.Select(n => n.Trim().ToLower()).ToList();
            if (normalizedTagSource != null)
            {
                var tagSource = normalizedTagSource;
                illustrations = illustrations.Where(i => i.IllustrationTags.Any(it => !it.IsRejected && tagNames.Contains(it.Tag.NormalizedName) && it.Source == tagSource));
            }
            else
            {
                illustrations = illustrations.Where(i => i.IllustrationTags.Any(it => !it.IsRejected && tagNames.Contains(it.Tag.NormalizedName)));
            }
        }

        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            var category = query.Category;
            if (normalizedTagSource != null)
            {
                var tagSource = normalizedTagSource;
                illustrations = illustrations.Where(i => i.IllustrationTags.Any(it => !it.IsRejected && it.Tag.Category == category && it.Source == tagSource));
            }
            else
            {
                illustrations = illustrations.Where(i => i.IllustrationTags.Any(it => !it.IsRejected && it.Tag.Category == category));
            }
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = $"%{query.Search.Trim()}%";
            illustrations = illustrations.Where(i =>
                (i.Title != null && EF.Functions.ILike(i.Title, pattern)) ||
                (i.Description != null && EF.Functions.ILike(i.Description, pattern)) ||
                i.Files.Any(f => EF.Functions.ILike(f.FileName, pattern)) ||
                i.IllustrationTags.Any(it => !it.IsRejected && (
                    EF.Functions.ILike(it.Tag.Name, pattern) ||
                    (it.Tag.DisplayNamesJson != null && EF.Functions.ILike(AppDbContext.JsonbAsText(it.Tag.DisplayNamesJson), pattern)))) ||
                i.IllustrationAuthors.Any(ia => EF.Functions.ILike(ia.Author.Name, pattern)));
        }

        if (query.AuthorIds is { Count: > 0 })
        {
            var authorIds = query.AuthorIds;
            illustrations = illustrations.Where(i => i.IllustrationAuthors.Any(ia => authorIds.Contains(ia.AuthorId)));
        }

        if (query.AuthorNames is { Count: > 0 })
        {
            var authorNames = query.AuthorNames.Select(n => n.ToLower()).ToList();
            illustrations = illustrations.Where(i => i.IllustrationAuthors.Any(ia => authorNames.Contains(ia.Author.Name.ToLower())));
        }

        if (!string.IsNullOrWhiteSpace(query.Source))
        {
            var source = query.Source;
            illustrations = illustrations.Where(i => i.Files.Any(f => f.RootName == source) || i.Source == source);
        }

        if (query.HasMissingFiles == true)
        {
            illustrations = illustrations.Where(i => i.Files.Any(f => f.IsMissing));
        }

        if (query.Untagged == true)
        {
            illustrations = illustrations.Where(i => !i.IllustrationTags.Any(it => !it.IsRejected));
        }

        if (query.Unattributed == true)
        {
            illustrations = illustrations.Where(i => !i.IllustrationAuthors.Any());
        }

        if (query.HasMultipleFiles == true)
        {
            illustrations = illustrations.Where(i => i.Files.Count > 1);
        }

        if (!string.IsNullOrWhiteSpace(query.Rating))
        {
            var rating = query.Rating.Trim().ToLowerInvariant();
            illustrations = rating == "unrated"
                ? illustrations.Where(i => i.Rating == null)
                : illustrations.Where(i => i.Rating == rating);
        }
        else if (query.ExcludeExplicit == true)
        {
            illustrations = illustrations.Where(i => i.Rating != "explicit");
        }

        if (query.AutoTagged.HasValue)
        {
            illustrations = query.AutoTagged.Value
                ? illustrations.Where(i => i.AutoTaggedAt != null)
                : illustrations.Where(i => i.AutoTaggedAt == null);
        }

        if (!string.IsNullOrWhiteSpace(query.PixivSyncStatus))
        {
            var syncStatus = query.PixivSyncStatus.Trim().ToLowerInvariant();
            illustrations = syncStatus switch
            {
                "synced" => illustrations.Where(i => i.ExternalSources.Any(s => s.Platform == "pixiv" && s.SyncStatus == "synced")),
                "unsynced" => illustrations.Where(i => !i.ExternalSources.Any(s => s.Platform == "pixiv" && s.SyncStatus == "synced")),
                "deleted_on_source" or "failed" or "not_matched" => illustrations.Where(i =>
                    i.ExternalSources.Any(s => s.Platform == "pixiv" && s.SyncStatus == syncStatus)),
                _ => illustrations
            };
        }

        if (!string.IsNullOrWhiteSpace(query.Orientation))
        {
            var orientation = query.Orientation.Trim().ToLowerInvariant();
            illustrations = orientation switch
            {
                "landscape" => illustrations.Where(i => i.Files
                    .OrderBy(f => f.LastModified)
                    .Take(1)
                    .Any(f => f.Width > 0 && f.Height > 0 && (double)f.Width / f.Height >= 1.2)),
                "portrait" => illustrations.Where(i => i.Files
                    .OrderBy(f => f.LastModified)
                    .Take(1)
                    .Any(f => f.Width > 0 && f.Height > 0 && (double)f.Width / f.Height <= 0.85)),
                "square" => illustrations.Where(i => i.Files
                    .OrderBy(f => f.LastModified)
                    .Take(1)
                    .Any(f => f.Width > 0 && f.Height > 0 && (double)f.Width / f.Height > 0.85 && (double)f.Width / f.Height < 1.2)),
                _ => illustrations
            };
        }

        if (query.MinLongEdge is > 0)
        {
            var minLongEdge = query.MinLongEdge.Value;
            illustrations = illustrations.Where(i => i.Files
                .OrderBy(f => f.LastModified)
                .Take(1)
                .Any(f => f.Width >= minLongEdge || f.Height >= minLongEdge));
        }

        if (query.MaxLongEdge is > 0)
        {
            var maxLongEdge = query.MaxLongEdge.Value;
            illustrations = illustrations.Where(i => i.Files
                .OrderBy(f => f.LastModified)
                .Take(1)
                .Any(f => f.Width > 0 && f.Height > 0 && f.Width <= maxLongEdge && f.Height <= maxLongEdge));
        }

        if (query.MinWidth is > 0)
        {
            var minWidth = query.MinWidth.Value;
            illustrations = illustrations.Where(i => i.Files
                .OrderBy(f => f.LastModified)
                .Take(1)
                .Any(f => f.Width >= minWidth));
        }

        if (query.MinHeight is > 0)
        {
            var minHeight = query.MinHeight.Value;
            illustrations = illustrations.Where(i => i.Files
                .OrderBy(f => f.LastModified)
                .Take(1)
                .Any(f => f.Height >= minHeight));
        }

        if (query.Extensions is { Count: > 0 })
        {
            var normalizedExtensions = query.Extensions
                .Where(ext => !string.IsNullOrWhiteSpace(ext))
                .Select(ext => ext.Trim().ToLowerInvariant())
                .Select(ext => ext.StartsWith('.') ? ext : $".{ext}")
                .Distinct()
                .ToList();

            if (normalizedExtensions.Count > 0)
            {
                illustrations = illustrations.Where(i => i.Files.Any(f => normalizedExtensions.Contains(f.FileExtension.ToLower())));
            }
        }

        if (query.HasDuplicates == true)
        {
            var duplicateChecksums = await _dbContext.IllustrationFiles
                .GroupBy(f => f.Checksum)
                .Where(g => g.Count() > 1)
                .Select(g => g.Key)
                .ToListAsync(cancellationToken);

            illustrations = duplicateChecksums.Count > 0
                ? illustrations.Where(i => i.Files.Any(f => duplicateChecksums.Contains(f.Checksum)))
                : illustrations.Where(i => false);
        }

        return illustrations;
    }

    private sealed record TimelineCandidate(Guid Id, DateTimeOffset CreatedAt);

    private sealed class TimelineProjection
    {
        public Guid Id { get; init; }
        public bool IsFavorite { get; init; }
        public DateTimeOffset CreatedAt { get; init; }
        public List<TimelineTagProjection> Tags { get; init; } = new();
        public TimelineFileProjection? MainFile { get; init; }
    }

    private sealed class TimelineTagProjection
    {
        public Guid TagId { get; init; }
        public string Name { get; init; } = null!;
        public string? Category { get; init; }
        public string? Source { get; init; }
        public float? Confidence { get; init; }
        public string? DisplayNamesJson { get; init; }
    }

    private sealed class TimelineFileProjection
    {
        public Guid Id { get; init; }
        public int Width { get; init; }
        public int Height { get; init; }
        public double? AspectRatio { get; init; }
    }

    private sealed class DuplicateFileProjection
    {
        public string Checksum { get; init; } = null!;
        public List<Guid> IllustrationIds { get; init; } = new();
    }

    private sealed class TimelineIndexProjection
    {
        public DateTimeOffset CreatedAt { get; init; }
        public Guid? CoverFileId { get; init; }
    }

    private static DateTimeOffset GetMonthStart(int year, int month)
    {
        return new DateTimeOffset(year, month, 1, 0, 0, 0, TimeSpan.Zero);
    }

    private static int GetTagCategoryRank(string? category)
    {
        return category?.Trim().ToLowerInvariant() switch
        {
            "character" => 0,
            "copyright" => 1,
            "style" => 2,
            "general" => 3,
            "meta" => 4,
            _ => 5
        };
    }

    private static string NormalizeTagSourceKey(string? source)
    {
        return source?.Trim().ToLowerInvariant() switch
        {
            "ai" => "ai",
            "pixiv" => "pixiv",
            _ => "manual"
        };
    }

    private static List<IllustrationTimelineTagDto> SortAndSlimTimelineTags(IReadOnlyCollection<TimelineTagProjection> tags)
    {
        if (tags.Count == 0)
        {
            return new List<IllustrationTimelineTagDto>();
        }

        const int maxPerSource = 4;
        var buckets = new Dictionary<string, List<TimelineTagProjection>>(3)
        {
            ["manual"] = new(),
            ["pixiv"] = new(),
            ["ai"] = new()
        };

        foreach (var tag in tags)
        {
            buckets[NormalizeTagSourceKey(tag.Source)].Add(tag);
        }

        var result = new List<IllustrationTimelineTagDto>(Math.Min(tags.Count, maxPerSource * 3));
        foreach (var key in new[] { "manual", "pixiv", "ai" })
        {
            var sorted = buckets[key]
                .OrderBy(t => GetTagCategoryRank(t.Category))
                .ThenByDescending(t => t.Confidence ?? -1f)
                .ThenBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
                .Take(maxPerSource);

            foreach (var t in sorted)
            {
                result.Add(new IllustrationTimelineTagDto
                {
                    Id = t.TagId,
                    Name = t.Name,
                    Category = t.Category,
                    Source = t.Source,
                    Confidence = t.Confidence,
                    DisplayNamesJson = t.DisplayNamesJson
                });
            }
        }

        return result;
    }

    private async Task<IllustrationTimelineResultDto> BuildTimelineResultAsync(
        IReadOnlyCollection<TimelineProjection> pageItems,
        CancellationToken cancellationToken)
    {
        var timelineResult = new IllustrationTimelineResultDto();
        var monthGroups = pageItems
            .GroupBy(x => new { x.CreatedAt.Year, x.CreatedAt.Month })
            .OrderByDescending(g => g.Key.Year)
            .ThenByDescending(g => g.Key.Month)
            .ToList();

        foreach (var monthGroup in monthGroups)
        {
            var year = monthGroup.Key.Year;
            var month = monthGroup.Key.Month;
            var dayGroups = monthGroup
                .GroupBy(x => x.CreatedAt.Date)
                .OrderByDescending(g => g.Key)
                .ToList();

            foreach (var group in dayGroups)
            {
                var day = group.Key;
                var dayBoundary = new DateTimeOffset(day.Year, day.Month, day.Day, 0, 0, 0, TimeSpan.Zero);
                var dayDto = new IllustrationTimelineDayDto
                {
                    Day = day.ToString("yyyy-MM-dd")
                };

                foreach (var item in group)
                {
                    dayDto.List.Add(new IllustrationTimelineItemDto
                    {
                        Id = item.Id,
                        IsFavorite = item.IsFavorite,
                        CreatedAt = item.CreatedAt,
                        TotalTagCount = item.Tags.Count,
                        MainFile = item.MainFile == null
                            ? null
                            : new IllustrationTimelineFileDto
                            {
                                Id = item.MainFile.Id,
                                Width = item.MainFile.Width,
                                Height = item.MainFile.Height,
                                AspectRatio = item.MainFile.AspectRatio
                            },
                        Tags = SortAndSlimTimelineTags(item.Tags)
                    });
                }

                timelineResult.Result.Add(dayDto);
                timelineResult.Extra.Days[dayBoundary.ToString("O")] = new IllustrationTimelineExtraDayInfoDto
                {
                    Count = group.Count(),
                    Year = year,
                    Month = month,
                    M = dayBoundary
                };
            }
        }

        var mainFileIds = pageItems
            .Where(p => p.MainFile != null)
            .Select(p => p.MainFile!.Id)
            .ToList();

        if (mainFileIds.Count == 0)
        {
            return timelineResult;
        }

        var fileChecksums = await _dbContext.IllustrationFiles
            .Where(f => mainFileIds.Contains(f.Id))
            .GroupBy(f => f.Checksum)
            .Select(g => new DuplicateFileProjection
            {
                Checksum = g.Key,
                IllustrationIds = g.Select(f => f.IllustrationId).Distinct().ToList()
            })
            .ToListAsync(cancellationToken);

        foreach (var entry in fileChecksums)
        {
            if (!timelineResult.DuplicateFiles.DuplicateFiles.ContainsKey(entry.Checksum))
            {
                timelineResult.DuplicateFiles.DuplicateFiles[entry.Checksum] = new List<Guid>();
            }

            timelineResult.DuplicateFiles.DuplicateFiles[entry.Checksum].AddRange(entry.IllustrationIds);
        }

        return timelineResult;
    }

    public async Task<IllustrationDetailDto?> GetIllustrationByIdAsync(
        Guid id,
        bool includeDeleted = false,
        CancellationToken cancellationToken = default)
    {
        var query = includeDeleted
            ? _dbContext.Illustrations
            : _dbContext.Illustrations.Where(i => !i.IsDeleted);

        var detail = await EntityFrameworkQueryableExtensions.FirstOrDefaultAsync(
            query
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
                }),
            cancellationToken);

        if (detail == null)
        {
            return null;
        }

        var pixivSource = detail.ExternalSources.FirstOrDefault(s =>
            s.Platform == "pixiv" && !string.IsNullOrWhiteSpace(s.ExternalId));

        if (pixivSource != null)
        {
            var relatedRows = await _dbContext.IllustrationExternalSources
                .AsNoTracking()
                .Where(s =>
                    s.Platform == "pixiv" &&
                    s.ExternalId == pixivSource.ExternalId &&
                    !s.Illustration.IsDeleted)
                .Select(s => new
                {
                    s.IllustrationId,
                    s.Illustration.Title,
                    s.Illustration.CreatedAt,
                    s.PageIndex,
                    MainFile = s.Illustration.Files
                        .OrderBy(f => f.LastModified)
                        .Select(f => new { f.Id, f.FileName })
                        .FirstOrDefault()
                })
                .ToListAsync(cancellationToken);

            detail.RelatedPages = relatedRows
                .OrderBy(r => r.PageIndex ?? int.MaxValue)
                .ThenBy(r => r.CreatedAt)
                .Select(r => new IllustrationRelatedPageDto
                {
                    IllustrationId = r.IllustrationId,
                    MainFileId = r.MainFile?.Id,
                    Title = r.Title,
                    PageIndex = r.PageIndex,
                    FileName = r.MainFile?.FileName,
                    IsCurrent = r.IllustrationId == detail.Id
                })
                .ToList();
        }

        return detail;
    }
}
