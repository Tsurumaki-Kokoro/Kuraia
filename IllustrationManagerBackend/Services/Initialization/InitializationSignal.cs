namespace IllustrationManagerBackend.Services.Initialization;

/// <summary>
/// Lightweight wakeup signal to nudge <see cref="LibraryInitializationHostedService"/>
/// immediately when a run starts, resumes, retries, or a linked job finishes.
/// </summary>
public sealed class InitializationSignal
{
    private readonly SemaphoreSlim _semaphore = new(0, 1);

    public void Notify()
    {
        try
        {
            _semaphore.Release();
        }
        catch (SemaphoreFullException)
        {
            // Already signaled; one pending wakeup is sufficient.
        }
    }

    public async Task WaitAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        await _semaphore.WaitAsync(timeout, cancellationToken);
    }
}
