using Kuraia.Backend.Application.Illustrations;
using Kuraia.Backend.Application.Tags;
using Kuraia.Backend.Domain;
using Kuraia.Backend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kuraia.Backend.Services.Tags;

public class TagService : ITagService
{
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 100;

    private readonly AppDbContext _dbContext;
    private readonly ITagGlossaryService _glossaryService;
    private readonly ITagUsageCache _tagUsageCache;

    public TagService(AppDbContext dbContext, ITagGlossaryService glossaryService, ITagUsageCache tagUsageCache)
    {
        _dbContext = dbContext;
        _glossaryService = glossaryService;
        _tagUsageCache = tagUsageCache;
    }

    public async Task<PagedResult<TagListItemDto>> GetTagsAsync(
        TagQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        var hasIds = query.Ids is { Count: > 0 };
        var page = query.Page <= 0 ? 1 : query.Page;
        var pageSize = hasIds
            ? Math.Min(Math.Max(query.PageSize <= 0 ? DefaultPageSize : query.PageSize, query.Ids!.Count), 500)
            : (query.PageSize <= 0 ? DefaultPageSize : Math.Min(query.PageSize, MaxPageSize));

        var tags = _dbContext.Tags.AsNoTracking().AsQueryable();

        if (hasIds)
        {
            var idSet = query.Ids!;
            tags = tags.Where(t => idSet.Contains(t.Id));
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = $"%{query.Search.Trim()}%";
            tags = tags.Where(t =>
                EF.Functions.ILike(t.Name, pattern) ||
                (t.DisplayNamesJson != null && EF.Functions.ILike(AppDbContext.JsonbAsText(t.DisplayNamesJson), pattern)));
        }

        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            tags = tags.Where(t => t.Category == query.Category);
        }

        if (query.UntranslatedOnly == true)
        {
            tags = tags.Where(t => t.DisplayNamesJson == null);
        }

        var sourceFilter = query.Source?.Trim().ToLowerInvariant() switch
        {
            "ai" => "ai",
            "pixiv" => "pixiv",
            "manual" => "manual",
            _ => null
        };

        var matchedTags = await tags
            .Select(t => new TagProjection(t.Id, t.Name, t.Category, t.DisplayNamesJson))
            .ToListAsync(cancellationToken);

        var countsById = await _tagUsageCache.GetCountsAsync(cancellationToken);

        IEnumerable<TagProjection> filtered = matchedTags;
        if (sourceFilter == "ai")
        {
            filtered = filtered.Where(t => countsById.TryGetValue(t.Id, out var c) && c.Ai > 0);
        }
        else if (sourceFilter == "pixiv")
        {
            filtered = filtered.Where(t => countsById.TryGetValue(t.Id, out var c) && c.Pixiv > 0);
        }
        else if (sourceFilter == "manual")
        {
            filtered = filtered.Where(t =>
            {
                countsById.TryGetValue(t.Id, out var c);
                return c.Manual > 0 || (c.Total == 0 && !string.Equals(t.Category, "pixiv", StringComparison.OrdinalIgnoreCase));
            });
        }

        int GetUsageForSort(Guid id)
        {
            if (!countsById.TryGetValue(id, out var c)) return 0;
            return sourceFilter switch
            {
                "ai" => c.Ai,
                "pixiv" => c.Pixiv,
                "manual" => c.Manual,
                _ => c.Total
            };
        }

        static int GetCategoryPriority(string? category) =>
            category?.Trim().ToLowerInvariant() switch
            {
                "character" => 0,
                "copyright" => 1,
                _ => 2
            };

        var sortDirection = (query.SortDirection ?? "asc").ToLowerInvariant();
        var sortBy = (query.SortBy ?? "name").ToLowerInvariant();
        IOrderedEnumerable<TagProjection> ordered = sortBy switch
        {
            "usagecount" or "priority" => sortDirection == "asc"
                ? filtered
                    .OrderBy(t => GetCategoryPriority(t.Category))
                    .ThenBy(t => GetUsageForSort(t.Id))
                    .ThenBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
                : filtered
                    .OrderBy(t => GetCategoryPriority(t.Category))
                    .ThenByDescending(t => GetUsageForSort(t.Id))
                    .ThenBy(t => t.Name, StringComparer.OrdinalIgnoreCase),
            "category" => sortDirection == "asc"
                ? filtered.OrderBy(t => t.Category, StringComparer.OrdinalIgnoreCase).ThenBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
                : filtered.OrderByDescending(t => t.Category, StringComparer.OrdinalIgnoreCase).ThenBy(t => t.Name, StringComparer.OrdinalIgnoreCase),
            _ => sortDirection == "asc"
                ? filtered.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
                : filtered.OrderByDescending(t => t.Name, StringComparer.OrdinalIgnoreCase)
        };

        var orderedList = ordered.ToList();
        var totalItems = (long)orderedList.Count;
        var totalPages = totalItems == 0
            ? 0
            : (int)Math.Ceiling(totalItems / (double)pageSize);

        var skip = (page - 1) * pageSize;
        var items = orderedList
            .Skip(skip)
            .Take(pageSize)
            .Select(t =>
            {
                countsById.TryGetValue(t.Id, out var c);
                return new TagListItemDto
                {
                    Id = t.Id,
                    Name = t.Name,
                    Category = t.Category,
                    DisplayNamesJson = t.DisplayNamesJson,
                    UsageCount = c.Total,
                    AiUsageCount = c.Ai,
                    PixivUsageCount = c.Pixiv,
                    ManualUsageCount = c.Manual
                };
            })
            .ToList();

        return new PagedResult<TagListItemDto>
        {
            Page = page,
            PageSize = pageSize,
            TotalItems = totalItems,
            TotalPages = totalPages,
            Items = items
        };
    }

    private sealed record TagProjection(Guid Id, string Name, string? Category, string? DisplayNamesJson);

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

        var trimmedName = request.Name.Trim();
        string? displayNamesJson = null;
        if (!string.IsNullOrWhiteSpace(request.DisplayNamesJson))
        {
            var parsed = TagDisplayNameCodec.Parse(request.DisplayNamesJson);
            parsed.IsManual = parsed.Locales.Count > 0 || parsed.Aliases.Count > 0;
            displayNamesJson = TagDisplayNameCodec.Serialize(parsed);
        }
        else
        {
            displayNamesJson = _glossaryService.EnrichDisplayNamesJson(trimmedName);
        }

        var tag = new Tag
        {
            Id = Guid.NewGuid(),
            Name = trimmedName,
            NormalizedName = normalizedName,
            Category = request.Category,
            DisplayNamesJson = displayNamesJson
        };

        _dbContext.Tags.Add(tag);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new TagListItemDto
        {
            Id = tag.Id,
            Name = tag.Name,
            Category = tag.Category,
            DisplayNamesJson = tag.DisplayNamesJson,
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

        if (request.DisplayNamesJson.HasValue)
        {
            if (string.IsNullOrWhiteSpace(request.DisplayNamesJson.Value))
            {
                tag.DisplayNamesJson = null;
            }
            else
            {
                var parsed = TagDisplayNameCodec.Parse(request.DisplayNamesJson.Value);
                parsed.IsManual = parsed.Locales.Count > 0 || parsed.Aliases.Count > 0;
                tag.DisplayNamesJson = TagDisplayNameCodec.Serialize(parsed);
            }
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        var countsById = await _tagUsageCache.GetCountsAsync(cancellationToken);
        countsById.TryGetValue(id, out var counts);

        return new TagListItemDto
        {
            Id = tag.Id,
            Name = tag.Name,
            Category = tag.Category,
            DisplayNamesJson = tag.DisplayNamesJson,
            UsageCount = counts.Total,
            AiUsageCount = counts.Ai,
            PixivUsageCount = counts.Pixiv,
            ManualUsageCount = counts.Manual
        };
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
        _tagUsageCache.Invalidate();
        return true;
    }
}
