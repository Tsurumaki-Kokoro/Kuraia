using IllustrationManagerBackend.Application.Duplicates;

namespace IllustrationManagerBackend.Services.Duplicates;

public interface IDuplicateService
{
    Task<List<DuplicateGroupDto>> GetDuplicateGroupsAsync(CancellationToken cancellationToken = default);
}
