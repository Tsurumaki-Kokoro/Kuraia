using System.Text.Json;
using Kuraia.Backend.Application.Illustrations;
using Kuraia.Backend.Application.Jobs;
using Kuraia.Backend.Domain;
using Kuraia.Backend.Infrastructure.Persistence;
using Kuraia.Backend.Services.Initialization;
using Microsoft.EntityFrameworkCore;

namespace Kuraia.Backend.Services.Jobs;

public sealed class BackgroundJobService : IBackgroundJobService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly AppDbContext _dbContext;
    private readonly BackgroundJobCoordinator _coordinator;
    private readonly InitializationSignal _initSignal;

    public BackgroundJobService(
        AppDbContext dbContext,
        BackgroundJobCoordinator coordinator,
        InitializationSignal initSignal)
    {
        _dbContext = dbContext;
        _coordinator = coordinator;
        _initSignal = initSignal;
    }

    public async Task<BackgroundJobDto> EnqueueAsync(
        string jobType,
        string? payloadJson = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedType = jobType.Trim().ToLowerInvariant();
        if (!BackgroundJobTypes.IsValid(normalizedType))
        {
            throw new ArgumentException($"Unsupported job type: {jobType}", nameof(jobType));
        }

        var hasActiveSameType = await _dbContext.BackgroundJobs
            .AnyAsync(j =>
                j.JobType == normalizedType &&
                (j.Status == BackgroundJobStatuses.Queued || j.Status == BackgroundJobStatuses.Running),
                cancellationToken);

        if (hasActiveSameType)
        {
            throw new InvalidOperationException($"A '{normalizedType}' job is already queued or running.");
        }

        var now = DateTimeOffset.UtcNow;
        var entity = new BackgroundJob
        {
            Id = Guid.NewGuid(),
            JobType = normalizedType,
            Status = BackgroundJobStatuses.Queued,
            PayloadJson = payloadJson,
            QueuedAt = now,
            UpdatedAt = now
        };

        _dbContext.BackgroundJobs.Add(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _coordinator.Enqueue(entity.Id, entity.JobType);
        return ToDto(entity);
    }

    public async Task<PagedResult<BackgroundJobDto>> GetJobsAsync(
        BackgroundJobQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        var page = query.Page <= 0 ? 1 : query.Page;
        var pageSize = query.PageSize <= 0 ? 20 : Math.Min(query.PageSize, 100);

        var jobsQuery = _dbContext.BackgroundJobs.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.JobType))
        {
            var jobType = query.JobType.Trim().ToLowerInvariant();
            jobsQuery = jobsQuery.Where(j => j.JobType == jobType);
        }

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            var status = query.Status.Trim().ToLowerInvariant();
            jobsQuery = jobsQuery.Where(j => j.Status == status);
        }

        var totalItems = await jobsQuery.LongCountAsync(cancellationToken);
        var totalPages = totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize);

        var entities = await jobsQuery
            .OrderByDescending(j => j.QueuedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<BackgroundJobDto>
        {
            Page = page,
            PageSize = pageSize,
            TotalItems = totalItems,
            TotalPages = totalPages,
            Items = entities.Select(ToDto).ToList()
        };
    }

    public async Task<List<BackgroundJobDto>> GetActiveJobsAsync(CancellationToken cancellationToken = default)
    {
        var entities = await _dbContext.BackgroundJobs
            .AsNoTracking()
            .Where(j => j.Status == BackgroundJobStatuses.Queued || j.Status == BackgroundJobStatuses.Running)
            .OrderBy(j => j.QueuedAt)
            .ToListAsync(cancellationToken);

        return entities.Select(ToDto).ToList();
    }

    public async Task<BackgroundJobDto?> GetJobByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.BackgroundJobs
            .AsNoTracking()
            .FirstOrDefaultAsync(j => j.Id == id, cancellationToken);

        return entity is null ? null : ToDto(entity);
    }

    public async Task<BackgroundJobDto?> CancelJobAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.BackgroundJobs
            .FirstOrDefaultAsync(j => j.Id == id, cancellationToken);

        if (entity is null)
        {
            return null;
        }

        if (entity.Status == BackgroundJobStatuses.Queued)
        {
            var now = DateTimeOffset.UtcNow;
            entity.Status = BackgroundJobStatuses.Cancelled;
            entity.CompletedAt = now;
            entity.UpdatedAt = now;
            entity.ErrorMessage = "Cancelled before execution.";
            await _dbContext.SaveChangesAsync(cancellationToken);
            _initSignal.Notify();
        }
        else if (entity.Status == BackgroundJobStatuses.Running)
        {
            var signalled = _coordinator.TryCancelRunning(entity.Id);
            if (!signalled)
            {
                var now = DateTimeOffset.UtcNow;
                var updated = await _dbContext.BackgroundJobs
                    .Where(j => j.Id == entity.Id &&
                                (j.Status == BackgroundJobStatuses.Running || j.Status == BackgroundJobStatuses.Queued))
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(j => j.Status, BackgroundJobStatuses.Cancelled)
                        .SetProperty(j => j.CurrentItemLabel, (string?)null)
                        .SetProperty(j => j.ErrorMessage, "Cancelled by user.")
                        .SetProperty(j => j.CompletedAt, now)
                        .SetProperty(j => j.UpdatedAt, now),
                        cancellationToken);

                if (updated > 0)
                {
                    _initSignal.Notify();
                }

                var refreshed = await _dbContext.BackgroundJobs
                    .AsNoTracking()
                    .FirstOrDefaultAsync(j => j.Id == id, cancellationToken);
                return refreshed is null ? null : ToDto(refreshed);
            }
        }

        return ToDto(entity);
    }

    internal static BackgroundJobDto ToDto(BackgroundJob entity)
    {
        var samples = new List<BackgroundJobErrorSample>();
        if (!string.IsNullOrWhiteSpace(entity.ErrorSamplesJson))
        {
            try
            {
                samples = JsonSerializer.Deserialize<List<BackgroundJobErrorSample>>(entity.ErrorSamplesJson, JsonOptions)
                          ?? new List<BackgroundJobErrorSample>();
            }
            catch
            {
                // Ignore malformed JSON samples
            }
        }

        return new BackgroundJobDto
        {
            Id = entity.Id,
            JobType = entity.JobType,
            Status = entity.Status,
            PayloadJson = entity.PayloadJson,
            TotalItems = entity.TotalItems,
            ProcessedItems = entity.ProcessedItems,
            SucceededItems = entity.SucceededItems,
            FailedItems = entity.FailedItems,
            SkippedItems = entity.SkippedItems,
            CurrentItemLabel = entity.CurrentItemLabel,
            ResultSummaryJson = entity.ResultSummaryJson,
            ErrorMessage = entity.ErrorMessage,
            ErrorSamples = samples,
            QueuedAt = entity.QueuedAt,
            StartedAt = entity.StartedAt,
            CompletedAt = entity.CompletedAt,
            UpdatedAt = entity.UpdatedAt
        };
    }
}
