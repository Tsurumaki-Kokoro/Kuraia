using IllustrationManagerBackend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IllustrationManagerBackend.Services.Jobs;

/// <summary>
/// 使用独立 DI Scope 节流持久化任务进度，避免与工作线程自身的 DbContext 发生并发冲突。
/// </summary>
public sealed class ThrottledJobProgressReporter : IJobProgressReporter
{
    private static readonly TimeSpan MinPersistInterval = TimeSpan.FromMilliseconds(1200);

    private readonly Guid _jobId;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly SemaphoreSlim _persistLock = new(1, 1);
    private DateTimeOffset _lastPersistedAt = DateTimeOffset.MinValue;

    public ThrottledJobProgressReporter(Guid jobId, IServiceScopeFactory scopeFactory)
    {
        _jobId = jobId;
        _scopeFactory = scopeFactory;
    }

    public async Task ReportAsync(
        JobProgressSnapshot snapshot,
        bool force = false,
        CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        if (!force && (now - _lastPersistedAt) < MinPersistInterval)
        {
            return;
        }

        if (!await _persistLock.WaitAsync(force ? Timeout.InfiniteTimeSpan : TimeSpan.Zero, cancellationToken))
        {
            return;
        }

        try
        {
            now = DateTimeOffset.UtcNow;
            if (!force && (now - _lastPersistedAt) < MinPersistInterval)
            {
                return;
            }

            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            await db.BackgroundJobs
                .Where(j => j.Id == _jobId)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(j => j.TotalItems, snapshot.TotalItems)
                    .SetProperty(j => j.ProcessedItems, snapshot.ProcessedItems)
                    .SetProperty(j => j.SucceededItems, snapshot.SucceededItems)
                    .SetProperty(j => j.FailedItems, snapshot.FailedItems)
                    .SetProperty(j => j.SkippedItems, snapshot.SkippedItems)
                    .SetProperty(j => j.CurrentItemLabel, snapshot.CurrentItemLabel)
                    .SetProperty(j => j.UpdatedAt, now),
                    cancellationToken);

            _lastPersistedAt = now;
        }
        finally
        {
            _persistLock.Release();
        }
    }
}
