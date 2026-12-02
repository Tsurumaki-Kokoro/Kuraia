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

    public TagService(AppDbContext dbContext, ITagGlossaryService glossaryService)
    {
        _dbContext = dbContext;
        _glossaryService = glossaryService;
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

        var tags = _dbContext.Tags.AsQueryable();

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

        if (sourceFilter is "ai" or "pixiv")
        {
            tags = tags.Where(t => t.IllustrationTags.Any(it => !it.IsRejected && !it.Illustration.IsDeleted && it.Source == sourceFilter));
        }
        else if (sourceFilter == "manual")
        {
            tags = tags.Where(t =>
                t.IllustrationTags.Any(it => !it.IsRejected && !it.Illustration.IsDeleted && it.Source == "manual") ||
                (!t.IllustrationTags.Any(it => !it.IsRejected && !it.Illustration.IsDeleted) && t.Category != "pixiv"));
        }

        var sortDirection = (query.SortDirection ?? "asc").ToLowerInvariant();
        tags = (query.SortBy ?? "name").ToLowerInvariant() switch
        {
            "usagecount" or "priority" => sourceFilter != null
                ? (sortDirection == "asc"
                    ? tags
                        .OrderBy(t => t.Category != null && t.Category.ToLower() == "character"
                            ? 0
                            : (t.Category != null && t.Category.ToLower() == "copyright" ? 1 : 2))
                        .ThenBy(t => t.IllustrationTags.Count(it => !it.IsRejected && !it.Illustration.IsDeleted && it.Source == sourceFilter))
                        .ThenBy(t => t.Name)
                    : tags
                        .OrderBy(t => t.Category != null && t.Category.ToLower() == "character"
                            ? 0
                            : (t.Category != null && t.Category.ToLower() == "copyright" ? 1 : 2))
                        .ThenByDescending(t => t.IllustrationTags.Count(it => !it.IsRejected && !it.Illustration.IsDeleted && it.Source == sourceFilter))
                        .ThenBy(t => t.Name))
                : (sortDirection == "asc"
                    ? tags
                        .OrderBy(t => t.Category != null && t.Category.ToLower() == "character"
                            ? 0
                            : (t.Category != null && t.Category.ToLower() == "copyright" ? 1 : 2))
                        .ThenBy(t => t.IllustrationTags.Count(it => !it.IsRejected && !it.Illustration.IsDeleted))
                        .ThenBy(t => t.Name)
                    : tags
                        .OrderBy(t => t.Category != null && t.Category.ToLower() == "character"
                            ? 0
                            : (t.Category != null && t.Category.ToLower() == "copyright" ? 1 : 2))
                        .ThenByDescending(t => t.IllustrationTags.Count(it => !it.IsRejected && !it.Illustration.IsDeleted))
                        .ThenBy(t => t.Name)),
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
                DisplayNamesJson = t.DisplayNamesJson,
                UsageCount = t.IllustrationTags.Count(it => !it.IsRejected && !it.Illustration.IsDeleted),
                AiUsageCount = t.IllustrationTags.Count(it => !it.IsRejected && !it.Illustration.IsDeleted && it.Source == "ai"),
                PixivUsageCount = t.IllustrationTags.Count(it => !it.IsRejected && !it.Illustration.IsDeleted && it.Source == "pixiv"),
                ManualUsageCount = t.IllustrationTags.Count(it => !it.IsRejected && !it.Illustration.IsDeleted && it.Source == "manual")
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

        return await _dbContext.Tags
            .Where(t => t.Id == id)
            .Select(t => new TagListItemDto
            {
                Id = t.Id,
                Name = t.Name,
                Category = t.Category,
                DisplayNamesJson = t.DisplayNamesJson,
                UsageCount = t.IllustrationTags.Count(it => !it.IsRejected && !it.Illustration.IsDeleted),
                AiUsageCount = t.IllustrationTags.Count(it => !it.IsRejected && !it.Illustration.IsDeleted && it.Source == "ai"),
                PixivUsageCount = t.IllustrationTags.Count(it => !it.IsRejected && !it.Illustration.IsDeleted && it.Source == "pixiv"),
                ManualUsageCount = t.IllustrationTags.Count(it => !it.IsRejected && !it.Illustration.IsDeleted && it.Source == "manual")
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
