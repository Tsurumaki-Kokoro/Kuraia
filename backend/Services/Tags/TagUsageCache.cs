using Kuraia.Backend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Kuraia.Backend.Services.Tags;

public sealed class TagUsageCache : ITagUsageCache
{
    private static readonly TimeSpan FreshTtl = TimeSpan.FromSeconds(45);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<TagUsageCache> _logger;
    private readonly object _syncLock = new();

    private IReadOnlyDictionary<Guid, TagUsageCounts>? _cachedCounts;
    private DateTimeOffset _cachedAtUtc = DateTimeOffset.MinValue;
    private Task<IReadOnlyDictionary<Guid, TagUsageCounts>>? _inFlightRefresh;

    public TagUsageCache(IServiceScopeFactory scopeFactory, ILogger<TagUsageCache> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task<IReadOnlyDictionary<Guid, TagUsageCounts>> GetCountsAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyDictionary<Guid, TagUsageCounts>? staleSnapshot = null;
        Task<IReadOnlyDictionary<Guid, TagUsageCounts>> refreshTask;

        lock (_syncLock)
        {
            if (_cachedCounts != null)
            {
                if (DateTimeOffset.UtcNow - _cachedAtUtc < FreshTtl)
                {
                    return _cachedCounts;
                }

                staleSnapshot = _cachedCounts;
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

    public void Invalidate()
    {
        lock (_syncLock)
        {
            _cachedAtUtc = DateTimeOffset.MinValue;
        }
    }

    private async Task<IReadOnlyDictionary<Guid, TagUsageCounts>> RefreshCacheAsync()
    {
        try
        {
            var fresh = await ComputeCountsAsync(_scopeFactory);
            lock (_syncLock)
            {
                _cachedCounts = fresh;
                _cachedAtUtc = DateTimeOffset.UtcNow;
            }
            return fresh;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to refresh cached tag usage counts.");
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

    private static async Task<IReadOnlyDictionary<Guid, TagUsageCounts>> ComputeCountsAsync(IServiceScopeFactory scopeFactory)
    {
        using var scope = scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        dbContext.Database.SetCommandTimeout(TimeSpan.FromSeconds(120));

        var rows = await dbContext.IllustrationTags
            .AsNoTracking()
            .Where(it => !it.IsRejected && !it.Illustration.IsDeleted)
            .GroupBy(it => new { it.TagId, it.Source })
            .Select(g => new
            {
                g.Key.TagId,
                g.Key.Source,
                Count = g.Count()
            })
            .ToListAsync();

        var accumulators = new Dictionary<Guid, (int Total, int Ai, int Pixiv, int Manual)>();
        foreach (var row in rows)
        {
            accumulators.TryGetValue(row.TagId, out var current);
            var total = current.Total + row.Count;
            var ai = current.Ai;
            var pixiv = current.Pixiv;
            var manual = current.Manual;

            switch (row.Source?.Trim().ToLowerInvariant())
            {
                case "ai":
                    ai += row.Count;
                    break;
                case "pixiv":
                    pixiv += row.Count;
                    break;
                default:
                    manual += row.Count;
                    break;
            }

            accumulators[row.TagId] = (total, ai, pixiv, manual);
        }

        var result = new Dictionary<Guid, TagUsageCounts>(accumulators.Count);
        foreach (var kv in accumulators)
        {
            result[kv.Key] = new TagUsageCounts(kv.Value.Total, kv.Value.Ai, kv.Value.Pixiv, kv.Value.Manual);
        }

        return result;
    }
}
