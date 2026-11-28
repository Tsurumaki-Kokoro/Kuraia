using IllustrationManagerBackend.Application.Initialization;
using IllustrationManagerBackend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IllustrationManagerBackend.Services.Initialization;

public sealed class InitializationReconciler : IInitializationReconciler
{
    private const int MaxErrorLength = 950;
    private readonly AppDbContext _dbContext;

    public InitializationReconciler(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task ReconcileItemAsync(
        Guid? runId,
        Guid illustrationId,
        string track,
        string status,
        string? errorMessage,
        bool incrementAttempt,
        CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        var truncatedError = string.IsNullOrWhiteSpace(errorMessage)
            ? null
            : errorMessage.Trim().Length > MaxErrorLength
                ? errorMessage.Trim()[..MaxErrorLength]
                : errorMessage.Trim();

        if (runId.HasValue)
        {
            await _dbContext.LibraryInitializationItems
                .Where(i =>
                    i.RunId == runId.Value &&
                    i.IllustrationId == illustrationId &&
                    i.Track == track)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(i => i.Status, status)
                    .SetProperty(i => i.ErrorMessage, truncatedError)
                    .SetProperty(i => i.ProcessedAt, now)
                    .SetProperty(i => i.AttemptCount, i => incrementAttempt ? i.AttemptCount + 1 : i.AttemptCount),
                    cancellationToken);
            return;
        }

        // Targeted single/multi-select actions also check off pending/failed items in any active or paused run.
        await _dbContext.LibraryInitializationItems
            .Where(i =>
                i.IllustrationId == illustrationId &&
                i.Track == track &&
                (i.Status == InitializationItemStatuses.Pending || i.Status == InitializationItemStatuses.Failed) &&
                InitializationRunStatuses.ActiveOrPaused.Contains(i.Run.Status))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(i => i.Status, status)
                .SetProperty(i => i.ErrorMessage, truncatedError)
                .SetProperty(i => i.ProcessedAt, now)
                .SetProperty(i => i.AttemptCount, i => incrementAttempt ? i.AttemptCount + 1 : i.AttemptCount),
                cancellationToken);
    }
}
