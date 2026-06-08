using IllustrationManagerBackend.Application.Illustrations;
using IllustrationManagerBackend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IllustrationManagerBackend.Services.Illustrations;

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

        var illustrations = _dbContext.Illustrations.AsQueryable();

        // Soft delete filtering
        if (query.OnlyDeleted)
        {
            illustrations = illustrations.Where(i => i.IsDeleted);
        }
        else if (!query.IncludeDeleted)
        {
            illustrations = illustrations.Where(i => !i.IsDeleted);
        }

        // Filtering
        if (query.IsFavorite.HasValue)
        {
            illustrations = illustrations.Where(i => i.IsFavorite == query.IsFavorite.Value);
        }

        if (query.TagIds is { Count: > 0 })
        {
            var tagIds = query.TagIds;
            illustrations = illustrations.Where(i => i.IllustrationTags.Any(it => tagIds.Contains(it.TagId)));
        }

        if (query.TagNames is { Count: > 0 })
        {
            var tagNames = query.TagNames.Select(n => n.ToLower()).ToList();
            illustrations = illustrations.Where(i => i.IllustrationTags.Any(it => tagNames.Contains(it.Tag.Name.ToLower())));
        }

        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            var category = query.Category;
            illustrations = illustrations.Where(i => i.IllustrationTags.Any(it => it.Tag.Category == category));
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            illustrations = illustrations.Where(i =>
                (i.Title != null && EF.Functions.Like(i.Title, $"%{search}%")) ||
                (i.Description != null && EF.Functions.Like(i.Description, $"%{search}%")));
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
            illustrations = illustrations.Where(i => i.Source == source);
        }

        if (query.HasMissingFiles == true)
        {
            illustrations = illustrations.Where(i => i.Files.Any(f => f.IsMissing));
        }

        if (query.HasDuplicates == true)
        {
            var duplicateChecksums = await _dbContext.IllustrationFiles
                .GroupBy(f => f.Checksum)
                .Where(g => g.Count() > 1)
                .Select(g => g.Key)
                .ToListAsync(cancellationToken);

            if (duplicateChecksums.Count > 0)
            {
                illustrations = illustrations.Where(i => i.Files.Any(f => duplicateChecksums.Contains(f.Checksum)));
            }
            else
            {
                illustrations = illustrations.Where(i => false);
            }
        }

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
                MainFile = i.Files
                    .OrderBy(f => f.LastModified)
                    .Select(f => new IllustrationFileSummaryDto
                    {
                        Id = f.Id,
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
                    .Select(it => new IllustrationTagDto
                    {
                        Id = it.TagId,
                        Name = it.Tag.Name,
                        Category = it.Tag.Category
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

        var illustrations = _dbContext.Illustrations.AsQueryable();

        // Soft delete filtering
        if (query.OnlyDeleted)
        {
            illustrations = illustrations.Where(i => i.IsDeleted);
        }
        else if (!query.IncludeDeleted)
        {
            illustrations = illustrations.Where(i => !i.IsDeleted);
        }

        // Filtering
        if (query.IsFavorite.HasValue)
        {
            illustrations = illustrations.Where(i => i.IsFavorite == query.IsFavorite.Value);
        }

        if (query.TagIds is { Count: > 0 })
        {
            var tagIds = query.TagIds;
            illustrations = illustrations.Where(i => i.IllustrationTags.Any(it => tagIds.Contains(it.TagId)));
        }

        if (query.TagNames is { Count: > 0 })
        {
            var tagNames = query.TagNames.Select(n => n.ToLower()).ToList();
            illustrations = illustrations.Where(i => i.IllustrationTags.Any(it => tagNames.Contains(it.Tag.Name.ToLower())));
        }

        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            var category = query.Category;
            illustrations = illustrations.Where(i => i.IllustrationTags.Any(it => it.Tag.Category == category));
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            illustrations = illustrations.Where(i =>
                (i.Title != null && EF.Functions.Like(i.Title, $"%{search}%")) ||
                (i.Description != null && EF.Functions.Like(i.Description, $"%{search}%")));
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
            illustrations = illustrations.Where(i => i.Source == source);
        }

        if (query.HasMissingFiles == true)
        {
            illustrations = illustrations.Where(i => i.Files.Any(f => f.IsMissing));
        }

        if (query.HasDuplicates == true)
        {
            var duplicateChecksums = await _dbContext.IllustrationFiles
                .GroupBy(f => f.Checksum)
                .Where(g => g.Count() > 1)
                .Select(g => g.Key)
                .ToListAsync(cancellationToken);

            if (duplicateChecksums.Count > 0)
            {
                illustrations = illustrations.Where(i => i.Files.Any(f => duplicateChecksums.Contains(f.Checksum)));
            }
            else
            {
                illustrations = illustrations.Where(i => false);
            }
        }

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
                    .Select(it => new TimelineTagProjection
                    {
                        TagId = it.TagId,
                        Name = it.Tag.Name,
                        Category = it.Tag.Category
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

        // 按“年-月”分组，并按最新月份到最旧月份倒序（这里通常只有一个月）
        var monthGroups = pageItems
            .GroupBy(x => new { x.CreatedAt.Year, x.CreatedAt.Month })
            .OrderByDescending(g => g.Key.Year)
            .ThenByDescending(g => g.Key.Month)
            .ToList();

        var timelineResult = new IllustrationTimelineResultDto();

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
                var dayString = day.ToString("yyyy-MM-dd");
                var dayBoundary = new DateTimeOffset(day.Year, day.Month, day.Day, 0, 0, 0, TimeSpan.Zero);

                var dayDto = new IllustrationTimelineDayDto
                {
                    Day = dayString
                };

                foreach (var item in group)
                {
                    var timelineItem = new IllustrationTimelineItemDto
                    {
                        Id = item.Id,
                        IsFavorite = item.IsFavorite,
                        MainFile = item.MainFile == null
                            ? null
                            : new IllustrationTimelineFileDto
                            {
                                Id = item.MainFile.Id,
                                Width = item.MainFile.Width,
                                Height = item.MainFile.Height,
                                AspectRatio = item.MainFile.AspectRatio
                            },
                        Tags = item.Tags
                            .Select(t => new IllustrationTimelineTagDto
                            {
                                Id = t.TagId,
                                Name = t.Name,
                                Category = t.Category
                            })
                            .ToList()
                    };

                    dayDto.List.Add(timelineItem);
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

        // Duplicate files 仍然基于当前月份内的主文件
        var mainFileIds = pageItems
            .Where(p => p.MainFile != null)
            .Select(p => p.MainFile!.Id)
            .ToList();

        if (mainFileIds.Count > 0)
        {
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
        }

        return new PagedResult<IllustrationTimelineResultDto>
        {
            Page = page,
            PageSize = pageSize,
            TotalItems = pageItems.Count,
            TotalPages = 1,
            Items = new List<IllustrationTimelineResultDto> { timelineResult }
        };
    }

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

    public async Task<IllustrationDetailDto?> GetIllustrationByIdAsync(
        Guid id,
        bool includeDeleted = false,
        CancellationToken cancellationToken = default)
    {
        var query = includeDeleted
            ? _dbContext.Illustrations
            : _dbContext.Illustrations.Where(i => !i.IsDeleted);

        return await EntityFrameworkQueryableExtensions.FirstOrDefaultAsync(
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
                    IsDeleted = i.IsDeleted,
                    DeletedAt = i.DeletedAt,
                    DeletedBy = i.DeletedBy,
                    Files = i.Files
                        .OrderBy(f => f.LastModified)
                        .Select(f => new IllustrationFileSummaryDto
                        {
                            Id = f.Id,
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
                        .Select(it => new IllustrationTagDto
                        {
                            Id = it.TagId,
                            Name = it.Tag.Name,
                            Category = it.Tag.Category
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
                }),
            cancellationToken);
    }
}
