namespace IllustrationManagerBackend.Services.Jobs;

public sealed record JobProgressSnapshot(
    int TotalItems,
    int ProcessedItems,
    int SucceededItems,
    int FailedItems,
    int SkippedItems,
    string? CurrentItemLabel = null);

public interface IJobProgressReporter
{
    Task ReportAsync(JobProgressSnapshot snapshot, bool force = false, CancellationToken cancellationToken = default);
}
