using IllustrationManagerBackend.Application.Jobs;
using IllustrationManagerBackend.Services.Initialization;
using IllustrationManagerBackend.Services.Settings;

namespace IllustrationManagerBackend.Services.Jobs;

/// <summary>
/// Optional periodic incremental import trigger. Reads effective automation settings
/// dynamically and reschedules immediately when updated in RuntimeSettingsService.
/// </summary>
public sealed class LibraryAutomationHostedService : BackgroundService
{
    private readonly IRuntimeSettingsService _runtimeSettings;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<LibraryAutomationHostedService> _logger;

    public LibraryAutomationHostedService(
        IRuntimeSettingsService runtimeSettings,
        IServiceScopeFactory scopeFactory,
        ILogger<LibraryAutomationHostedService> logger)
    {
        _runtimeSettings = runtimeSettings;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var isFirstLoop = true;

        while (!stoppingToken.IsCancellationRequested)
        {
            var options = _runtimeSettings.GetEffectiveAutomation();
            if (!options.AutoImportEnabled)
            {
                _logger.LogInformation("Scheduled incremental import is disabled (waiting for runtime settings update).");
                try
                {
                    await _runtimeSettings.WaitForChangeAsync(stoppingToken);
                    isFirstLoop = false;
                    continue;
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
            }

            var changeToken = _runtimeSettings.GetChangeToken();
            using var loopCts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, changeToken);
            var loopToken = loopCts.Token;

            var initialDelay = isFirstLoop
                ? TimeSpan.FromSeconds(Math.Clamp(options.InitialDelaySeconds, 5, 3600))
                : TimeSpan.FromSeconds(2);
            var interval = TimeSpan.FromMinutes(Math.Clamp(options.ImportIntervalMinutes, 1, 1440));
            isFirstLoop = false;

            _logger.LogInformation("Scheduled incremental import enabled every {Minutes} minutes.", interval.TotalMinutes);

            try
            {
                await Task.Delay(initialDelay, loopToken);

                using var timer = new PeriodicTimer(interval);
                do
                {
                    await TryEnqueueImportAsync(loopToken);
                }
                while (await timer.WaitForNextTickAsync(loopToken));
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (OperationCanceledException) when (changeToken.IsCancellationRequested)
            {
                _logger.LogInformation("Automation settings updated; rescheduling scheduled import loop.");
            }
        }
    }

    private async Task TryEnqueueImportAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var initService = scope.ServiceProvider.GetRequiredService<ILibraryInitializationService>();
            if (await initService.HasActiveOrPausedRunAsync(cancellationToken))
            {
                _logger.LogDebug("Skipped scheduled incremental import while library initialization is active.");
                return;
            }

            var jobService = scope.ServiceProvider.GetRequiredService<IBackgroundJobService>();
            await jobService.EnqueueAsync(BackgroundJobTypes.Import, null, cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogDebug("Skipped scheduled import enqueue: {Message}", ex.Message);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Scheduled incremental import failed to enqueue.");
        }
    }
}
