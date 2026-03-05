using System;
using System.Threading;
using System.Threading.Tasks;
using IllustrationManagerBackend.Domain;
using IllustrationManagerBackend.Infrastructure.Persistence;

namespace IllustrationManagerBackend.Services.Illustrations;

public class IllustrationCommandService : IIllustrationCommandService
{
    private readonly AppDbContext _dbContext;

    public IllustrationCommandService(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<bool> SoftDeleteIllustrationAsync(Guid id, string? deletedBy, CancellationToken cancellationToken = default)
    {
        var illustration = await _dbContext.Illustrations.FindAsync(new object[] { id }, cancellationToken);
        if (illustration == null)
        {
            return false;
        }

        if (illustration.IsDeleted)
        {
            // Idempotent: already deleted
            return true;
        }

        illustration.IsDeleted = true;
        illustration.DeletedAt = DateTimeOffset.UtcNow;
        illustration.DeletedBy = deletedBy;

        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> RestoreIllustrationAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var illustration = await _dbContext.Illustrations.FindAsync(new object[] { id }, cancellationToken);
        if (illustration == null)
        {
            return false;
        }

        if (!illustration.IsDeleted)
        {
            // Idempotent: not deleted
            return true;
        }

        illustration.IsDeleted = false;
        illustration.DeletedAt = null;
        illustration.DeletedBy = null;

        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }
}

