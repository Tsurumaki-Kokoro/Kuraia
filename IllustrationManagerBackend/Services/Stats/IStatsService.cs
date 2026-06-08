using IllustrationManagerBackend.Application.Stats;

namespace IllustrationManagerBackend.Services.Stats;

public interface IStatsService
{
    Task<StatsDto> GetStatsAsync(CancellationToken cancellationToken = default);
}
