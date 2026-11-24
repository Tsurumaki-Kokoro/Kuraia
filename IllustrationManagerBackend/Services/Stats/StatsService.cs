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

        var duplicateGroups = await activeFiles
            .GroupBy(f => f.Checksum)
            .Where(g => g.Count() > 1)
            .Select(g => new { Count = g.Count() })
            .ToListAsync(cancellationToken);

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
            DuplicateGroupCount = duplicateGroups.Count,
            DuplicateFileCount = duplicateGroups.Sum(g => (long)g.Count)
        };

        var topTags = await _dbContext.Tags
            .Select(t => new TagUsageDto
            {
                Id = t.Id,
                Name = t.Name,
                Category = t.Category,
                UsageCount = t.IllustrationTags.Count(it => !it.IsRejected && !it.Illustration.IsDeleted)
            })
            .Where(t => t.UsageCount > 0)
            .OrderByDescending(t => t.UsageCount)
            .ThenBy(t => t.Name)
            .Take(20)
            .ToListAsync(cancellationToken);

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
            .FirstOrDefaultAsync(cancellationToken);

        return new StatsDto
        {
            BasicCounts = basicCounts,
            TopTags = topTags,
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
