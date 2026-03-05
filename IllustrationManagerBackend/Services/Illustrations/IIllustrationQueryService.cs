using System.Threading;
using System.Threading.Tasks;
using IllustrationManagerBackend.Application.Illustrations;

namespace IllustrationManagerBackend.Services.Illustrations;

public interface IIllustrationQueryService
{
    Task<PagedResult<IllustrationListItemDto>> GetIllustrationsAsync(
        IllustrationQueryParameters query,
        CancellationToken cancellationToken = default);
}

