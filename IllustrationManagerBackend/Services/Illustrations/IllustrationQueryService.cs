using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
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
                IsFavorite = i.IsFavorite,
                MainFile = i.Files
                    .OrderBy(f => f.CreatedAt)
                    .Select(f => new IllustrationFileSummaryDto
                    {
                        Id = f.Id,
                        FilePath = f.FilePath,
                        FileName = f.FileName,
                        ThumbnailPath = f.ThumbnailPath,
                        Width = f.Width,
                        Height = f.Height,
                        AspectRatio = f.AspectRatio
                    })
                    .FirstOrDefault(),
                Tags = i.IllustrationTags
                    .Select(it => new IllustrationTagDto
                    {
                        Id = it.TagId,
                        Name = it.Tag.Name,
                        Category = it.Tag.Category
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

    public async Task<IllustrationDetailDto?> GetIllustrationByIdAsync(
        Guid id,
        bool includeDeleted = false,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Illustrations.AsQueryable();

        if (!includeDeleted)
        {
            query = query.Where(i => !i.IsDeleted);
        }

        return await query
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
                    .OrderBy(f => f.CreatedAt)
                    .Select(f => new IllustrationFileSummaryDto
                    {
                        Id = f.Id,
                        FilePath = f.FilePath,
                        FileName = f.FileName,
                        ThumbnailPath = f.ThumbnailPath,
                        Width = f.Width,
                        Height = f.Height,
                        AspectRatio = f.AspectRatio
                    })
                    .ToList(),
                Tags = i.IllustrationTags
                    .Select(it => new IllustrationTagDto
                    {
                        Id = it.TagId,
                        Name = it.Tag.Name,
                        Category = it.Tag.Category
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);
    }
}
