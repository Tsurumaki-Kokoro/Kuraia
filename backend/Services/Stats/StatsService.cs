using Kuraia.Backend.Application.Stats;
using Kuraia.Backend.Infrastructure.Persistence;
using Kuraia.Backend.Services.Tags;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Kuraia.Backend.Services.Stats;

public class StatsService : IStatsService
{
    private static readonly TimeSpan FreshTtl = TimeSpan.FromSeconds(45);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ITagUsageCache _tagUsageCache;
    private readonly ILogger<StatsService> _logger;
    private readonly object _syncLock = new();

    private StatsDto? _cachedStats;
    private DateTimeOffset _cachedAtUtc = DateTimeOffset.MinValue;
    private Task<StatsDto>? _inFlightRefresh;

    public StatsService(IServiceScopeFactory scopeFactory, ITagUsageCache tagUsageCache, ILogger<StatsService> logger)
    {
        _scopeFactory = scopeFactory;
        _tagUsageCache = tagUsageCache;
        _logger = logger;
    }

    public async Task<StatsDto> GetStatsAsync(CancellationToken cancellationToken = default)
    {
        StatsDto? staleSnapshot = null;
        Task<StatsDto> refreshTask;

        lock (_syncLock)
        {
            if (_cachedStats != null)
            {
                if (DateTimeOffset.UtcNow - _cachedAtUtc < FreshTtl)
                {
                    return _cachedStats;
                }

                // Return stale snapshot immediately and trigger a single background refresh
                staleSnapshot = _cachedStats;
                if (_inFlightRefresh == null || _inFlightRefresh.IsCompleted)
                {
                    _inFlightRefresh = RefreshCacheAsync();
                }

                return staleSnapshot;
            }

            if (_inFlightRefresh == null || _inFlightRefresh.IsCompleted)
            {
                _inFlightRefresh = RefreshCacheAsync();
            }

            refreshTask = _inFlightRefresh;
        }

        return await refreshTask.WaitAsync(cancellationToken);
    }

    private async Task<StatsDto> RefreshCacheAsync()
    {
        try
        {
            var fresh = await ComputeStatsAsync(_scopeFactory, _tagUsageCache);
            lock (_syncLock)
            {
                _cachedStats = fresh;
                _cachedAtUtc = DateTimeOffset.UtcNow;
            }
            return fresh;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to refresh cached library stats.");
            throw;
        }
        finally
        {
            lock (_syncLock)
            {
                if (_inFlightRefresh?.IsCompleted == true)
                {
                    _inFlightRefresh = null;
                }
            }
        }
    }

    private static async Task<StatsDto> ComputeStatsAsync(IServiceScopeFactory scopeFactory, ITagUsageCache tagUsageCache)
    {
        using var scope = scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        dbContext.Database.SetCommandTimeout(TimeSpan.FromSeconds(120));

        // 1. Duplicate group snapshot stats
        var dupStats = await dbContext.DuplicateGroupSnapshots
            .AsNoTracking()
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Groups = g.Count(),
                Files = g.Sum(x => (long)x.FileCount)
            })
            .SingleOrDefaultAsync();

        // 2. Single-pass conditional aggregate on Illustrations
        var illStats = await dbContext.Illustrations
            .AsNoTracking()
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total = g.LongCount(),
                Active = g.LongCount(i => !i.IsDeleted),
                Favorites = g.LongCount(i => !i.IsDeleted && i.IsFavorite),
                Deleted = g.LongCount(i => i.IsDeleted)
            })
            .SingleOrDefaultAsync();

        // 3 & 4. Untagged & Unattributed counts
        var untaggedCount = await dbContext.Illustrations
            .AsNoTracking()
            .LongCountAsync(i => !i.IsDeleted && !i.IllustrationTags.Any(it => !it.IsRejected));

        var unattributedCount = await dbContext.Illustrations
            .AsNoTracking()
            .LongCountAsync(i => !i.IsDeleted && !i.IllustrationAuthors.Any());

        // 5. Single-pass aggregate on active IllustrationFiles
        var fileGroups = await dbContext.IllustrationFiles
            .AsNoTracking()
            .Where(f => !f.Illustration.IsDeleted)
            .GroupBy(f => f.FileExtension)
            .Select(g => new
            {
                Extension = g.Key,
                Count = g.LongCount(),
                TotalSizeBytes = g.Sum(f => f.FileSizeBytes),
                MissingCount = g.LongCount(f => f.IsMissing),
                ValidDimCount = g.LongCount(f => f.Width > 0 && f.Height > 0),
                SumWidth = g.Sum(f => f.Width > 0 && f.Height > 0 ? (long)f.Width : 0L),
                SumHeight = g.Sum(f => f.Width > 0 && f.Height > 0 ? (long)f.Height : 0L)
            })
            .ToListAsync();

        var totalFiles = fileGroups.Sum(x => x.Count);
        var missingFileCount = fileGroups.Sum(x => x.MissingCount);
        var totalValidDim = fileGroups.Sum(x => x.ValidDimCount);
        double? avgWidth = totalValidDim > 0 ? (double)fileGroups.Sum(x => x.SumWidth) / totalValidDim : null;
        double? avgHeight = totalValidDim > 0 ? (double)fileGroups.Sum(x => x.SumHeight) / totalValidDim : null;

        var extensionStats = fileGroups
            .OrderByDescending(x => x.Count)
            .Select(x => new FileExtensionStatDto
            {
                Extension = x.Extension,
                Count = (int)Math.Min(int.MaxValue, x.Count),
                TotalSizeBytes = x.TotalSizeBytes
            })
            .ToList();

        var basicCounts = new BasicCountsDto
        {
            TotalIllustrations = illStats?.Total ?? 0,
            ActiveIllustrations = illStats?.Active ?? 0,
            TotalFiles = totalFiles,
            FavoriteCount = illStats?.Favorites ?? 0,
            DeletedCount = illStats?.Deleted ?? 0,
            MissingFileCount = missingFileCount,
            UntaggedCount = untaggedCount,
            UnattributedCount = unattributedCount,
            DuplicateGroupCount = dupStats?.Groups ?? 0,
            DuplicateFileCount = dupStats?.Files ?? 0
        };

        // 6. Reuse shared SWR tag usage counts (avoids scanning IllustrationTags again)
        var tagCountsById = await tagUsageCache.GetCountsAsync();

        var allTop = tagCountsById
            .OrderByDescending(kv => kv.Value.Total)
            .Take(20)
            .Select(kv => (TagId: kv.Key, Count: kv.Value.Total))
            .ToList();

        var aiTop = tagCountsById
            .Where(kv => kv.Value.Ai > 0)
            .OrderByDescending(kv => kv.Value.Ai)
            .Take(20)
            .Select(kv => (TagId: kv.Key, Count: kv.Value.Ai))
            .ToList();

        var pixivTop = tagCountsById
            .Where(kv => kv.Value.Pixiv > 0)
            .OrderByDescending(kv => kv.Value.Pixiv)
            .Take(20)
            .Select(kv => (TagId: kv.Key, Count: kv.Value.Pixiv))
            .ToList();

        var manualTop = tagCountsById
            .Where(kv => kv.Value.Manual > 0)
            .OrderByDescending(kv => kv.Value.Manual)
            .Take(20)
            .Select(kv => (TagId: kv.Key, Count: kv.Value.Manual))
            .ToList();

        var neededTagIds = allTop.Select(x => x.TagId)
            .Concat(aiTop.Select(x => x.TagId))
            .Concat(pixivTop.Select(x => x.TagId))
            .Concat(manualTop.Select(x => x.TagId))
            .Distinct()
            .ToList();

        // 7. Fetch only tag metadata (no correlated subqueries)
        var tagMetadataById = neededTagIds.Count == 0
            ? new Dictionary<Guid, TagMetaProjection>()
            : await dbContext.Tags
                .AsNoTracking()
                .Where(t => neededTagIds.Contains(t.Id))
                .Select(t => new TagMetaProjection(t.Id, t.Name, t.Category, t.DisplayNamesJson))
                .ToDictionaryAsync(t => t.Id);

        List<TagUsageDto> BuildTopTagList(IEnumerable<(Guid TagId, int Count)> counts) =>
            counts
                .Where(x => tagMetadataById.ContainsKey(x.TagId))
                .Select(x =>
                {
                    var meta = tagMetadataById[x.TagId];
                    var c = tagCountsById[x.TagId];
                    return new TagUsageDto
                    {
                        Id = meta.Id,
                        Name = meta.Name,
                        Category = meta.Category,
                        DisplayNamesJson = meta.DisplayNamesJson,
                        UsageCount = x.Count,
                        AiUsageCount = c.Ai,
                        PixivUsageCount = c.Pixiv,
                        ManualUsageCount = c.Manual
                    };
                })
                .OrderByDescending(t => t.UsageCount)
                .ThenBy(t => t.Name)
                .ToList();

        var topTags = BuildTopTagList(allTop);
        var topTagsBySource = new Dictionary<string, List<TagUsageDto>>
        {
            ["ai"] = BuildTopTagList(aiTop),
            ["pixiv"] = BuildTopTagList(pixivTop),
            ["manual"] = BuildTopTagList(manualTop)
        };

        // 8. Tag category counts
        var tagCategoryCounts = await dbContext.Tags
            .AsNoTracking()
            .GroupBy(t => t.Category)
            .Select(g => new TagCategoryCountDto
            {
                Category = g.Key,
                Count = g.Count()
            })
            .OrderByDescending(tc => tc.Count)
            .ToListAsync();

        // 9. Top authors (group IllustrationAuthors first, then lookup Author names)
        var authorCounts = await dbContext.IllustrationAuthors
            .AsNoTracking()
            .Where(ia => !ia.Illustration.IsDeleted)
            .GroupBy(ia => ia.AuthorId)
            .Select(g => new { AuthorId = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .Take(20)
            .ToListAsync();

        var authorIds = authorCounts.Select(x => x.AuthorId).ToList();
        var authorNames = authorIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.Authors
                .AsNoTracking()
                .Where(a => authorIds.Contains(a.Id))
                .Select(a => new { a.Id, a.Name })
                .ToDictionaryAsync(a => a.Id, a => a.Name);

        var topAuthors = authorCounts
            .Where(x => authorNames.ContainsKey(x.AuthorId))
            .Select(x => new AuthorUsageDto
            {
                Id = x.AuthorId,
                Name = authorNames[x.AuthorId],
                IllustrationCount = x.Count
            })
            .OrderByDescending(a => a.IllustrationCount)
            .ThenBy(a => a.Name)
            .ToList();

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
                AverageWidth = avgWidth,
                AverageHeight = avgHeight
            }
        };
    }

    private sealed record TagMetaProjection(Guid Id, string Name, string? Category, string? DisplayNamesJson);
}
