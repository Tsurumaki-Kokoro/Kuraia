namespace IllustrationManagerBackend.Services.Import.Models;

public enum ImportJobStatus
{
    Pending,
    Running,
    Completed,
    Failed
}

public class ImportJob
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public ImportJobStatus Status { get; set; } = ImportJobStatus.Pending;
    public DateTimeOffset QueuedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public string? Error { get; set; }
    public object? Result { get; set; }
}

