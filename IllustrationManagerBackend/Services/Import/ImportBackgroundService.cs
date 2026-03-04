using IllustrationManagerBackend.Application.Import;
using IllustrationManagerBackend.Services.Import.Models;

namespace IllustrationManagerBackend.Services.Import;

public class ImportBackgroundService : BackgroundService
{
    private readonly IImportJobQueue _queue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ImportBackgroundService> _logger;

    public ImportBackgroundService(IImportJobQueue queue, IServiceScopeFactory scopeFactory, ILogger<ImportBackgroundService> logger)
    {
        _queue = queue;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            if (!_queue.TryDequeue(out var job) || job is null)
            {
                await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
                continue;
            }

            try
            {
                job.Status = ImportJobStatus.Running;
                job.StartedAt = DateTimeOffset.UtcNow;

                using var scope = _scopeFactory.CreateScope();
                var importService = scope.ServiceProvider.GetRequiredService<IllustrationImportService>();

                var result = await importService.ImportAllAsync(stoppingToken);

                job.Status = ImportJobStatus.Completed;
                job.CompletedAt = DateTimeOffset.UtcNow;
                job.Result = result;
            }
            catch (Exception ex)
            {
                job.Status = ImportJobStatus.Failed;
                job.CompletedAt = DateTimeOffset.UtcNow;
                job.Error = ex.Message;
                _logger.LogError(ex, "Error while processing import job {JobId}", job.Id);
            }
        }
    }
}

