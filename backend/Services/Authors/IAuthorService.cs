using Kuraia.Backend.Application.Authors;
using Kuraia.Backend.Application.Illustrations;

namespace Kuraia.Backend.Services.Authors;

public interface IAuthorService
{
    Task<PagedResult<AuthorListItemDto>> GetAuthorsAsync(AuthorQueryParameters query, CancellationToken cancellationToken = default);
    Task<AuthorDetailDto?> GetAuthorByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<AuthorDetailDto> CreateAuthorAsync(CreateAuthorRequest request, CancellationToken cancellationToken = default);
    Task<AuthorDetailDto?> UpdateAuthorAsync(Guid id, UpdateAuthorRequest request, CancellationToken cancellationToken = default);
    Task<bool> DeleteAuthorAsync(Guid id, CancellationToken cancellationToken = default);
}
