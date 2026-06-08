using IllustrationManagerBackend.Application.Duplicates;
using IllustrationManagerBackend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IllustrationManagerBackend.Services.Duplicates;

public class DuplicateService : IDuplicateService
{
    private readonly AppDbContext _dbContext;

    public DuplicateService(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<List<DuplicateGroupDto>> GetDuplicateGroupsAsync(CancellationToken cancellationToken = default)
    {
        var duplicateChecksums = await _dbContext.IllustrationFiles
            .GroupBy(f => f.Checksum)
            .Where(g => g.Count() > 1)
            .OrderByDescending(g => g.Count())
            .Select(g => g.Key)
            .ToListAsync(cancellationToken);

        if (duplicateChecksums.Count == 0)
            return new List<DuplicateGroupDto>();

        var files = await _dbContext.IllustrationFiles
            .Where(f => duplicateChecksums.Contains(f.Checksum))
            .Select(f => new
            {
                f.Id,
                f.Checksum,
                f.FileName,
                f.FilePath,
                f.FileSizeBytes,
                f.Width,
                f.Height,
                f.ThumbnailPath,
                f.IllustrationId,
                IllustrationTitle = f.Illustration.Title
            })
            .ToListAsync(cancellationToken);

        var groups = files
            .GroupBy(f => f.Checksum)
            .Select(g => new DuplicateGroupDto
            {
                Checksum = g.Key,
                Count = g.Count(),
                TotalSizeBytes = g.Sum(f => f.FileSizeBytes),
                Files = g.Select(f => new DuplicateIllustrationDto
                {
                    FileId = f.Id,
                    IllustrationId = f.IllustrationId,
                    Title = f.IllustrationTitle,
                    FileName = f.FileName,
                    FilePath = f.FilePath,
                    FileSizeBytes = f.FileSizeBytes,
                    Width = f.Width,
                    Height = f.Height,
                    ThumbnailPath = f.ThumbnailPath
                }).ToList()
            })
            .OrderByDescending(g => g.Count)
            .ToList();

        return groups;
    }
}
