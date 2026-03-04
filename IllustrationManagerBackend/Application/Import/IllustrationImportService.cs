using IllustrationManagerBackend.Domain;
using IllustrationManagerBackend.Infrastructure.Persistence;
using IllustrationManagerBackend.Services.FileSystem;
using IllustrationManagerBackend.Services.Images;
using Microsoft.EntityFrameworkCore;

namespace IllustrationManagerBackend.Application.Import;

public class ImportResult
{
    public int NewIllustrations { get; set; }
    public int NewFiles { get; set; }
    public int UpdatedFiles { get; set; }
    public int SkippedExisting { get; set; }
}

public class IllustrationImportService
{
    private readonly AppDbContext _dbContext;
    private readonly IDirectoryScanner _directoryScanner;
    private readonly IFileHashService _fileHashService;
    private readonly IImageMetadataService _imageMetadataService;

    public IllustrationImportService(
        AppDbContext dbContext,
        IDirectoryScanner directoryScanner,
        IFileHashService fileHashService,
        IImageMetadataService imageMetadataService)
    {
        _dbContext = dbContext;
        _directoryScanner = directoryScanner;
        _fileHashService = fileHashService;
        _imageMetadataService = imageMetadataService;
    }

    public async Task<ImportResult> ImportAllAsync(CancellationToken cancellationToken = default)
    {
        var result = new ImportResult();

        // 关闭自动变更检测以提高批量导入性能，结束时还原
        var previousAutoDetect = _dbContext.ChangeTracker.AutoDetectChangesEnabled;
        _dbContext.ChangeTracker.AutoDetectChangesEnabled = false;

        try
        {
            // 一次性预加载所有 IllustrationFiles 及其 Illustration，用于内存查找
            var existingFilesList = await _dbContext.IllustrationFiles
                .Include(f => f.Illustration)
                .ToListAsync(cancellationToken);

            var filesByPath = existingFilesList
                .GroupBy(f => f.FilePath)
                .ToDictionary(g => g.Key, g => g.First());

            var filesByChecksum = existingFilesList
                .Where(_ => true)
                .GroupBy(f => f.Checksum)
                .ToDictionary(g => g.Key, g => g.First());

            var processedSinceLastSave = 0;
            const int batchSize = 100;

            await foreach (var file in _directoryScanner.ScanAllRootsAsync(cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();

                var sourcePath = Path.Combine(file.RootDirectory,
                    file.RelativePath.Replace('/', Path.DirectorySeparatorChar));

                if (!File.Exists(sourcePath))
                {
                    continue;
                }

                var checksum = await _fileHashService.ComputeChecksumAsync(sourcePath, cancellationToken);

                // 先按 FilePath 在内存中查找
                filesByPath.TryGetValue(file.RelativePath, out var existingFile);

                if (existingFile is not null)
                {
                    if (existingFile.Checksum == checksum)
                    {
                        result.SkippedExisting++;
                        continue;
                    }

                    // 文件内容变化：更新相关信息
                    var (metadata, thumbRelative) = await _imageMetadataService.ProcessImageAsync(file, cancellationToken);

                    existingFile.Checksum = checksum;
                    existingFile.FileSizeBytes = file.Length;
                    existingFile.Width = metadata.Width;
                    existingFile.Height = metadata.Height;
                    existingFile.AspectRatio = metadata.Width > 0 ? (double)metadata.Width / metadata.Height : null;
                    existingFile.ColorSpace = metadata.ColorSpace;
                    existingFile.ThumbnailPath = thumbRelative;
                    existingFile.LastScannedAt = DateTimeOffset.UtcNow;

                    result.UpdatedFiles++;
                    processedSinceLastSave++;

                    // 更新内存索引（checksum 可能变化）
                    if (!string.IsNullOrEmpty(checksum))
                    {
                        filesByChecksum[checksum] = existingFile;
                    }

                    if (processedSinceLastSave >= batchSize)
                    {
                        _dbContext.ChangeTracker.DetectChanges();
                        await _dbContext.SaveChangesAsync(cancellationToken);
                        processedSinceLastSave = 0;
                    }

                    continue;
                }

                // 新文件：按 checksum 在内存中查找是否存在相同内容
                filesByChecksum.TryGetValue(checksum, out var duplicate);

                Illustration illustration;

                if (duplicate is not null)
                {
                    // 相同内容，复用插图实体，增加一个文件记录
                    illustration = duplicate.Illustration;
                }
                else
                {
                    illustration = new Illustration
                    {
                        Id = Guid.NewGuid(),
                        Title = Path.GetFileNameWithoutExtension(file.FileName),
                        CreatedAt = DateTimeOffset.UtcNow,
                        UpdatedAt = DateTimeOffset.UtcNow,
                        Source = file.RootName,
                        IsFavorite = false
                    };

                    await _dbContext.Illustrations.AddAsync(illustration, cancellationToken);
                    result.NewIllustrations++;
                }

                var (newMetadata, newThumbRelative) = await _imageMetadataService.ProcessImageAsync(file, cancellationToken);

                var illustrationFile = new IllustrationFile
                {
                    Id = Guid.NewGuid(),
                    Illustration = illustration,
                    IllustrationId = illustration.Id,
                    FilePath = file.RelativePath,
                    FileName = file.FileName,
                    FileExtension = file.Extension,
                    FileSizeBytes = file.Length,
                    Checksum = checksum,
                    HashAlgorithm = "SHA256",
                    Width = newMetadata.Width,
                    Height = newMetadata.Height,
                    AspectRatio = newMetadata.Width > 0 ? (double)newMetadata.Width / newMetadata.Height : null,
                    ColorSpace = newMetadata.ColorSpace,
                    ThumbnailPath = newThumbRelative,
                    CreatedAt = DateTimeOffset.UtcNow,
                    LastScannedAt = DateTimeOffset.UtcNow,
                    IsMissing = false
                };

                await _dbContext.IllustrationFiles.AddAsync(illustrationFile, cancellationToken);

                // 更新内存索引，避免后续再次创建重复记录
                filesByPath[file.RelativePath] = illustrationFile;
                if (!string.IsNullOrEmpty(checksum))
                {
                    filesByChecksum[checksum] = illustrationFile;
                }

                result.NewFiles++;
                processedSinceLastSave++;

                if (processedSinceLastSave >= batchSize)
                {
                    _dbContext.ChangeTracker.DetectChanges();
                    await _dbContext.SaveChangesAsync(cancellationToken);
                    processedSinceLastSave = 0;
                }
            }

            if (processedSinceLastSave > 0)
            {
                _dbContext.ChangeTracker.DetectChanges();
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
        }
        finally
        {
            _dbContext.ChangeTracker.AutoDetectChangesEnabled = previousAutoDetect;
        }

        return result;
    }
}
