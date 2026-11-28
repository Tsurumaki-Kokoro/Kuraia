using IllustrationManagerBackend.Application.Jobs;
using IllustrationManagerBackend.Configuration;
using Microsoft.Extensions.Options;

namespace IllustrationManagerBackend.Services.Jobs;

/// <summary>
/// Optional periodic incremental import trigger. Post-import auto-tagging and Pixiv sync
/// are dispatched automatically per storage root when new illustrations are discovered.
/// </summary>
public sealed class LibraryAutomationHostedService : BackgroundService
{
    private readonly AutomationOptions _options;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<LibraryAutomationHostedService> _logger;

    public LibraryAutomationHostedService(
        IOptions<AutomationOptions> options,
        IServiceScopeFactory scopeFactory,
        ILogger<LibraryAutomationHostedService> logger)
    {
        _options = options.Value;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.AutoImportEnabled)
        {
            _logger.LogInformation("Scheduled incremental import is disabled (Automation:AutoImportEnabled = false).");
            return;
        }

        var initialDelay = TimeSpan.FromSeconds(Math.Clamp(_options.InitialDelaySeconds, 5, 3600));
        var interval = TimeSpan.FromMinutes(Math.Clamp(_options.ImportIntervalMinutes, 1, 1440));
        _logger.LogInformation("Scheduled incremental import enabled every {Minutes} minutes.", interval.TotalMinutes);

        try
        {
            await Task.Delay(initialDelay, stoppingToken);

            using var timer = new PeriodicTimer(interval);
            do
            {
                await TryEnqueueImportAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Host is shutting down
        }
    }

    private async Task TryEnqueueImportAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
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
