using IllustrationManagerBackend.Application.Stats;
using IllustrationManagerBackend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IllustrationManagerBackend.Services.Stats;

public class StatsService : IStatsService
{
    private readonly AppDbContext _dbContext;

    public StatsService(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<StatsDto> GetStatsAsync(CancellationToken cancellationToken = default)
    {
        var activeFiles = _dbContext.IllustrationFiles
            .Where(f => !f.Illustration.IsDeleted);

        var dupStats = await _dbContext.DuplicateGroupSnapshots
            .AsNoTracking()
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Groups = g.Count(),
                Files = g.Sum(x => (long)x.FileCount)
            })
            .SingleOrDefaultAsync(cancellationToken);

        var basicCounts = new BasicCountsDto
        {
            TotalIllustrations = await _dbContext.Illustrations.LongCountAsync(cancellationToken),
            ActiveIllustrations = await _dbContext.Illustrations.LongCountAsync(i => !i.IsDeleted, cancellationToken),
            TotalFiles = await activeFiles.LongCountAsync(cancellationToken),
            FavoriteCount = await _dbContext.Illustrations.LongCountAsync(i => !i.IsDeleted && i.IsFavorite, cancellationToken),
            DeletedCount = await _dbContext.Illustrations.LongCountAsync(i => i.IsDeleted, cancellationToken),
            MissingFileCount = await activeFiles.LongCountAsync(f => f.IsMissing, cancellationToken),
            UntaggedCount = await _dbContext.Illustrations
                .LongCountAsync(i => !i.IsDeleted && !i.IllustrationTags.Any(it => !it.IsRejected), cancellationToken),
            UnattributedCount = await _dbContext.Illustrations
                .LongCountAsync(i => !i.IsDeleted && !i.IllustrationAuthors.Any(), cancellationToken),
            DuplicateGroupCount = dupStats?.Groups ?? 0,
            DuplicateFileCount = dupStats?.Files ?? 0
        };

        var activeTagLinks = _dbContext.IllustrationTags
            .Where(it => !it.IsRejected && !it.Illustration.IsDeleted);

        var allTopCounts = await activeTagLinks
            .GroupBy(it => it.TagId)
            .Select(g => new { TagId = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .Take(20)
            .ToListAsync(cancellationToken);

        var aiTopCounts = await activeTagLinks
            .Where(it => it.Source == "ai")
            .GroupBy(it => it.TagId)
            .Select(g => new { TagId = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .Take(20)
            .ToListAsync(cancellationToken);

        var pixivTopCounts = await activeTagLinks
            .Where(it => it.Source == "pixiv")
            .GroupBy(it => it.TagId)
            .Select(g => new { TagId = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .Take(20)
            .ToListAsync(cancellationToken);

        var manualTopCounts = await activeTagLinks
            .Where(it => it.Source == "manual")
            .GroupBy(it => it.TagId)
            .Select(g => new { TagId = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .Take(20)
            .ToListAsync(cancellationToken);

        var neededTagIds = allTopCounts.Select(x => x.TagId)
            .Concat(aiTopCounts.Select(x => x.TagId))
            .Concat(pixivTopCounts.Select(x => x.TagId))
            .Concat(manualTopCounts.Select(x => x.TagId))
            .Distinct()
            .ToList();

        var tagMetadataById = neededTagIds.Count == 0
            ? new Dictionary<Guid, TagUsageDto>()
            : await _dbContext.Tags
                .Where(t => neededTagIds.Contains(t.Id))
                .Select(t => new TagUsageDto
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
                .ToDictionaryAsync(t => t.Id, cancellationToken);

        List<TagUsageDto> BuildTopTagList(IEnumerable<(Guid TagId, int Count)> counts) =>
            counts
                .Where(x => tagMetadataById.ContainsKey(x.TagId))
                .Select(x =>
                {
                    var meta = tagMetadataById[x.TagId];
                    return new TagUsageDto
                    {
                        Id = meta.Id,
                        Name = meta.Name,
                        Category = meta.Category,
                        DisplayNamesJson = meta.DisplayNamesJson,
                        UsageCount = x.Count,
                        AiUsageCount = meta.AiUsageCount,
                        PixivUsageCount = meta.PixivUsageCount,
                        ManualUsageCount = meta.ManualUsageCount
                    };
                })
                .OrderByDescending(t => t.UsageCount)
                .ThenBy(t => t.Name)
                .ToList();

        var topTags = BuildTopTagList(allTopCounts.Select(x => (x.TagId, x.Count)));
        var topTagsBySource = new Dictionary<string, List<TagUsageDto>>
        {
            ["ai"] = BuildTopTagList(aiTopCounts.Select(x => (x.TagId, x.Count))),
            ["pixiv"] = BuildTopTagList(pixivTopCounts.Select(x => (x.TagId, x.Count))),
            ["manual"] = BuildTopTagList(manualTopCounts.Select(x => (x.TagId, x.Count)))
        };

        var tagCategoryCounts = await _dbContext.Tags
            .GroupBy(t => t.Category)
            .Select(g => new TagCategoryCountDto
            {
                Category = g.Key,
                Count = g.Count()
            })
            .OrderByDescending(tc => tc.Count)
            .ToListAsync(cancellationToken);

        var topAuthors = await _dbContext.Authors
            .Select(a => new AuthorUsageDto
            {
                Id = a.Id,
                Name = a.Name,
                IllustrationCount = a.IllustrationAuthors.Count(ia => !ia.Illustration.IsDeleted)
            })
            .Where(a => a.IllustrationCount > 0)
            .OrderByDescending(a => a.IllustrationCount)
            .ThenBy(a => a.Name)
            .Take(20)
            .ToListAsync(cancellationToken);

        var extensionStats = await activeFiles
            .GroupBy(f => f.FileExtension)
            .Select(g => new FileExtensionStatDto
            {
                Extension = g.Key,
                Count = g.Count(),
                TotalSizeBytes = g.Sum(f => f.FileSizeBytes)
            })
            .OrderByDescending(fs => fs.Count)
            .ToListAsync(cancellationToken);

        var avgDimensions = await activeFiles
            .Where(f => f.Width > 0 && f.Height > 0)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                AvgWidth = g.Average(f => (double)f.Width),
                AvgHeight = g.Average(f => (double)f.Height)
            })
            .SingleOrDefaultAsync(cancellationToken);

        return new StatsDto
        {
            BasicCounts = basicCounts,
            TopTags = topTags,
            TopTagsBySource = topTagsBySource,
            TagCategoryCounts = tagCategoryCounts,
            TopAuthors = topAuthors,
            FileStats = new FileStatsDto
            {
                ByExtension = extensionStats,
                AverageWidth = avgDimensions?.AvgWidth,
                AverageHeight = avgDimensions?.AvgHeight
            }
        };
    }
}
