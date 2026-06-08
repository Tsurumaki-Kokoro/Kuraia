using IllustrationManagerBackend.Application.Illustrations;
using IllustrationManagerBackend.Application.Tags;

namespace IllustrationManagerBackend.Services.Tags;

public interface ITagService
{
    Task<PagedResult<TagListItemDto>> GetTagsAsync(TagQueryParameters query, CancellationToken cancellationToken = default);
    Task<List<string>> GetCategoriesAsync(CancellationToken cancellationToken = default);
    Task<TagListItemDto> CreateTagAsync(CreateTagRequest request, CancellationToken cancellationToken = default);
    Task<TagListItemDto?> UpdateTagAsync(Guid id, UpdateTagRequest request, CancellationToken cancellationToken = default);
    Task<bool> DeleteTagAsync(Guid id, CancellationToken cancellationToken = default);
}
