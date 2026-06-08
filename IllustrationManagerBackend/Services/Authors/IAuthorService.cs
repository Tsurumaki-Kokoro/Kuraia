using IllustrationManagerBackend.Application.Authors;
using IllustrationManagerBackend.Application.Illustrations;

namespace IllustrationManagerBackend.Services.Authors;

public interface IAuthorService
{
    Task<PagedResult<AuthorListItemDto>> GetAuthorsAsync(AuthorQueryParameters query, CancellationToken cancellationToken = default);
    Task<AuthorDetailDto?> GetAuthorByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<AuthorDetailDto> CreateAuthorAsync(CreateAuthorRequest request, CancellationToken cancellationToken = default);
    Task<AuthorDetailDto?> UpdateAuthorAsync(Guid id, UpdateAuthorRequest request, CancellationToken cancellationToken = default);
    Task<bool> DeleteAuthorAsync(Guid id, CancellationToken cancellationToken = default);
}
