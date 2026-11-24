using IllustrationManagerBackend.Application.Duplicates;

namespace IllustrationManagerBackend.Services.Duplicates;

public interface IDuplicateService
{
    Task<List<DuplicateGroupDto>> GetDuplicateGroupsAsync(CancellationToken cancellationToken = default);
    Task<ResolveDuplicatesResultDto> ResolveDuplicatesAsync(ResolveDuplicatesRequest request, CancellationToken cancellationToken = default);
}
