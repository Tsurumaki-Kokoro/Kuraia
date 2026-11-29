using Kuraia.Backend.Application.Stats;

namespace Kuraia.Backend.Services.Stats;

public interface IStatsService
{
    Task<StatsDto> GetStatsAsync(CancellationToken cancellationToken = default);
}
