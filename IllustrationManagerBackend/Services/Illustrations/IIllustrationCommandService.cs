using System;
using System.Threading;
using System.Threading.Tasks;

namespace IllustrationManagerBackend.Services.Illustrations;

public interface IIllustrationCommandService
{
    Task<bool> SoftDeleteIllustrationAsync(Guid id, string? deletedBy, CancellationToken cancellationToken = default);

    Task<bool> RestoreIllustrationAsync(Guid id, CancellationToken cancellationToken = default);
}
