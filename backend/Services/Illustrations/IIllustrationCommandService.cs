using System;
using System.Threading;
using System.Threading.Tasks;
using Kuraia.Backend.Application.Illustrations;

namespace Kuraia.Backend.Services.Illustrations;

public enum HardDeleteIllustrationResult
{
    NotFound,
    Active,
    Deleted
}

public interface IIllustrationCommandService
{
    Task<bool> SoftDeleteIllustrationAsync(Guid id, string? deletedBy, CancellationToken cancellationToken = default);
    Task<bool> RestoreIllustrationAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IllustrationDetailDto?> UpdateIllustrationAsync(Guid id, UpdateIllustrationRequest request, CancellationToken cancellationToken = default);
    Task<bool> AddTagAsync(Guid illustrationId, Guid tagId, CancellationToken cancellationToken = default);
    Task<bool> RemoveTagAsync(Guid illustrationId, Guid tagId, CancellationToken cancellationToken = default);
    Task<bool> AddAuthorAsync(Guid illustrationId, Guid authorId, CancellationToken cancellationToken = default);
    Task<bool> RemoveAuthorAsync(Guid illustrationId, Guid authorId, CancellationToken cancellationToken = default);
    Task<(HardDeleteIllustrationResult Status, HardDeleteIllustrationSummaryDto Summary)> HardDeleteIllustrationAsync(
        Guid id,
        bool deletePhysicalFiles = false,
        CancellationToken cancellationToken = default);
    Task<HardDeleteIllustrationSummaryDto> BulkHardDeleteIllustrationsAsync(
        BulkHardDeleteRequest request,
        CancellationToken cancellationToken = default);
    Task<BulkIllustrationResult> BulkUpdateIllustrationsAsync(
        BulkIllustrationRequest request,
        string? deletedBy,
        CancellationToken cancellationToken = default);
}
