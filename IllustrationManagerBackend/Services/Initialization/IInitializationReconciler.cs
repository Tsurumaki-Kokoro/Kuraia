namespace IllustrationManagerBackend.Services.Initialization;

public interface IInitializationReconciler
{
    Task ReconcileItemAsync(
        Guid? runId,
        Guid illustrationId,
        string track,
        string status,
        string? errorMessage,
        bool incrementAttempt,
        CancellationToken cancellationToken = default);
}
