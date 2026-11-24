using IllustrationManagerBackend.Application.Illustrations;
using IllustrationManagerBackend.Application.Tags;
using IllustrationManagerBackend.Domain;
using IllustrationManagerBackend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IllustrationManagerBackend.Services.Tags;

public class TagService : ITagService
{
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 100;

    private readonly AppDbContext _dbContext;

    public TagService(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PagedResult<TagListItemDto>> GetTagsAsync(
        TagQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        var page = query.Page <= 0 ? 1 : query.Page;
        var pageSize = query.PageSize <= 0 ? DefaultPageSize : Math.Min(query.PageSize, MaxPageSize);

        var tags = _dbContext.Tags.AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim().ToLower();
            tags = tags.Where(t => t.Name.ToLower().Contains(search));
        }

        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            tags = tags.Where(t => t.Category == query.Category);
        }

        var sortDirection = (query.SortDirection ?? "asc").ToLowerInvariant();
        tags = (query.SortBy ?? "name").ToLowerInvariant() switch
        {
            "usagecount" => sortDirection == "asc"
                ? tags.OrderBy(t => t.IllustrationTags.Count(it => !it.IsRejected && !it.Illustration.IsDeleted))
                : tags.OrderByDescending(t => t.IllustrationTags.Count(it => !it.IsRejected && !it.Illustration.IsDeleted)),
            "category" => sortDirection == "asc"
                ? tags.OrderBy(t => t.Category).ThenBy(t => t.Name)
                : tags.OrderByDescending(t => t.Category).ThenBy(t => t.Name),
            _ => sortDirection == "asc"
                ? tags.OrderBy(t => t.Name)
                : tags.OrderByDescending(t => t.Name)
        };

        var totalItems = await tags.LongCountAsync(cancellationToken);
        var totalPages = totalItems == 0
            ? 0
            : (int)Math.Ceiling(totalItems / (double)pageSize);

        var skip = (page - 1) * pageSize;

        var items = await tags
            .Skip(skip)
            .Take(pageSize)
            .Select(t => new TagListItemDto
            {
                Id = t.Id,
                Name = t.Name,
                Category = t.Category,
                UsageCount = t.IllustrationTags.Count(it => !it.IsRejected && !it.Illustration.IsDeleted)
            })
            .ToListAsync(cancellationToken);

        return new PagedResult<TagListItemDto>
        {
            Page = page,
            PageSize = pageSize,
            TotalItems = totalItems,
            TotalPages = totalPages,
            Items = items
        };
    }

    public async Task<List<string>> GetCategoriesAsync(CancellationToken cancellationToken = default)
    {
        return await _dbContext.Tags
            .Where(t => t.Category != null)
            .Select(t => t.Category!)
            .Distinct()
            .OrderBy(c => c)
            .ToListAsync(cancellationToken);
    }

    public async Task<TagListItemDto> CreateTagAsync(CreateTagRequest request, CancellationToken cancellationToken = default)
    {
        var normalizedName = NormalizeTagName(request.Name);
        var existing = await _dbContext.Tags
            .AnyAsync(t => t.NormalizedName == normalizedName, cancellationToken);

        if (existing)
        {
            throw new InvalidOperationException($"Tag with name '{request.Name}' already exists.");
        }

        var tag = new Tag
        {
            Id = Guid.NewGuid(),
            Name = request.Name.Trim(),
            NormalizedName = normalizedName,
            Category = request.Category
        };

        _dbContext.Tags.Add(tag);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new TagListItemDto
        {
            Id = tag.Id,
            Name = tag.Name,
            Category = tag.Category,
            UsageCount = 0
        };
    }

    public async Task<TagListItemDto?> UpdateTagAsync(Guid id, UpdateTagRequest request, CancellationToken cancellationToken = default)
    {
        var tag = await _dbContext.Tags.FindAsync(new object[] { id }, cancellationToken);
        if (tag == null) return null;

        if (request.Name.HasValue && !string.IsNullOrWhiteSpace(request.Name.Value))
        {
            var trimmedName = request.Name.Value.Trim();
            var normalizedName = NormalizeTagName(trimmedName);
            if (normalizedName != tag.NormalizedName)
            {
                var nameExists = await _dbContext.Tags
                    .AnyAsync(t => t.NormalizedName == normalizedName && t.Id != id, cancellationToken);
                if (nameExists)
                {
                    throw new InvalidOperationException($"Tag with name '{trimmedName}' already exists.");
                }
            }
            tag.Name = trimmedName;
            tag.NormalizedName = normalizedName;
        }

        if (request.Category.HasValue)
            tag.Category = request.Category.Value;

        await _dbContext.SaveChangesAsync(cancellationToken);

        return await _dbContext.Tags
            .Where(t => t.Id == id)
            .Select(t => new TagListItemDto
            {
                Id = t.Id,
                Name = t.Name,
                Category = t.Category,
                UsageCount = t.IllustrationTags.Count(it => !it.IsRejected && !it.Illustration.IsDeleted)
            })
            .FirstOrDefaultAsync(cancellationToken);
    }

    private static string NormalizeTagName(string name)
    {
        return name.Trim().ToLowerInvariant();
    }

    public async Task<bool> DeleteTagAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var tag = await _dbContext.Tags.FindAsync(new object[] { id }, cancellationToken);
        if (tag == null) return false;

        _dbContext.Tags.Remove(tag);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }
}
