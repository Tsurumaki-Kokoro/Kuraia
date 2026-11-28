using IllustrationManagerBackend.Application.Illustrations;
using IllustrationManagerBackend.Application.Initialization;

namespace IllustrationManagerBackend.Services.Initialization;

public interface ILibraryInitializationService
{
    Task<InitializationOverviewDto> GetOverviewAsync(CancellationToken cancellationToken = default);
    Task<InitializationRunDto?> GetRunByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PagedResult<InitializationItemDto>> GetItemsAsync(
        Guid runId,
        InitializationItemQueryParameters query,
        CancellationToken cancellationToken = default);

    Task<InitializationRunDto> StartRunAsync(
        StartInitializationRunRequest request,
        CancellationToken cancellationToken = default);

    Task<InitializationRunDto?> PauseRunAsync(Guid id, CancellationToken cancellationToken = default);
    Task<InitializationRunDto?> ResumeRunAsync(Guid id, CancellationToken cancellationToken = default);
    Task<InitializationRunDto?> CancelRunAsync(Guid id, CancellationToken cancellationToken = default);
    Task<InitializationRunDto?> RetryFailedAsync(
        Guid id,
        RetryInitializationFailedRequest request,
        CancellationToken cancellationToken = default);

    Task<bool> HasActiveOrPausedRunAsync(CancellationToken cancellationToken = default);
    Task EnsureManualImportAllowedAsync(CancellationToken cancellationToken = default);
    Task EnsureMissingScanAllowedAsync(CancellationToken cancellationToken = default);
}
