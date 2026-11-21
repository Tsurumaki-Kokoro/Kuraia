using System;
using System.Threading;
using System.Threading.Tasks;
using IllustrationManagerBackend.Application.Illustrations;

namespace IllustrationManagerBackend.Services.Illustrations;

public interface IIllustrationQueryService
{
    Task<PagedResult<IllustrationListItemDto>> GetIllustrationsAsync(
        IllustrationQueryParameters query,
        CancellationToken cancellationToken = default);

    Task<IllustrationDetailDto?> GetIllustrationByIdAsync(
        Guid id,
        bool includeDeleted = false,
        CancellationToken cancellationToken = default);

    Task<PagedResult<IllustrationTimelineResultDto>> GetIllustrationsTimelineAsync(
        IllustrationQueryParameters query,
        CancellationToken cancellationToken = default);

    Task<IllustrationTimelineWindowDto> GetIllustrationsTimelineWindowAsync(
        IllustrationQueryParameters query,
        CancellationToken cancellationToken = default);

    Task<IllustrationTimelineIndexDto> GetIllustrationsTimelineIndexAsync(
        IllustrationQueryParameters query,
        CancellationToken cancellationToken = default);
}
