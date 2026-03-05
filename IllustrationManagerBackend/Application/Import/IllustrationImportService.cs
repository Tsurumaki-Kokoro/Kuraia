using System.Threading.Channels;
using IllustrationManagerBackend.Domain;
using IllustrationManagerBackend.Infrastructure.Persistence;
using IllustrationManagerBackend.Services.FileSystem;
using IllustrationManagerBackend.Services.Images;
using Microsoft.EntityFrameworkCore;
using System.IO;

namespace IllustrationManagerBackend.Application.Import;

public class ImportResult
{
    public int NewIllustrations { get; set; }
    public int NewFiles { get; set; }
    public int UpdatedFiles { get; set; }
    public int SkippedExisting { get; set; }
}

// 表示一个已完成 I/O 和图像处理、可以写入数据库的导入项
internal sealed class ImportItem
{
    public required FileInfoModel File { get; init; }
    public required string SourcePath { get; init; }
    public required string Checksum { get; init; }
    public required ImageMetadata Metadata { get; init; }
    public required string ThumbnailRelativePath { get; init; }
    public required DateTimeOffset LastModified { get; init; }

    public bool IsExistingFile { get; init; }
    public IllustrationFile? ExistingFile { get; init; }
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

            // 有界 Channel，用于连接生产者（I/O + 图像处理）和消费者（DbContext 批量写入）
            const int channelCapacity = 500;
            var channel = Channel.CreateBounded<ImportItem>(new BoundedChannelOptions(channelCapacity)
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleReader = true,
                SingleWriter = false
            });

            // 消费者：单线程读取 Channel，更新内存索引并批量 SaveChanges
            var consumerTask = ConsumeAndPersistAsync(
                channel.Reader,
                filesByPath,
                filesByChecksum,
                result,
                cancellationToken);

            // 生产者：并行扫描目录、计算 checksum、生成缩略图与元数据，然后写入 Channel
            var producerTask = ProduceImportItemsAsync(channel.Writer, cancellationToken);

            await Task.WhenAll(producerTask, consumerTask);
        }
        finally
        {
            _dbContext.ChangeTracker.AutoDetectChangesEnabled = previousAutoDetect;
        }

        return result;
    }

    private async Task ProduceImportItemsAsync(
        ChannelWriter<ImportItem> writer,
        CancellationToken cancellationToken)
    {
        try
        {
            var parallelOptions = new ParallelOptions
            {
                CancellationToken = cancellationToken,
                MaxDegreeOfParallelism = Environment.ProcessorCount
            };

            // 收集所有文件项，再并行处理 I/O 和图像处理部分
            var files = new List<FileInfoModel>();
            await foreach (var file in _directoryScanner.ScanAllRootsAsync(cancellationToken))
            {
                files.Add(file);
            }

            await Parallel.ForEachAsync(files, parallelOptions, async (file, ct) =>
            {
                ct.ThrowIfCancellationRequested();

                var sourcePath = Path.Combine(file.RootDirectory,
                    file.RelativePath.Replace('/', Path.DirectorySeparatorChar));

                if (!File.Exists(sourcePath))
                {
                    return;
                }

                var checksum = await _fileHashService.ComputeChecksumAsync(sourcePath, ct);

                var lastModified = File.GetLastWriteTimeUtc(sourcePath);

                // 这里不访问 DbContext，仅做 I/O 和计算
                var (metadata, thumbRelative) = await _imageMetadataService.ProcessImageAsync(file, ct);

                var item = new ImportItem
                {
                    File = file,
                    SourcePath = sourcePath,
                    Checksum = checksum,
                    Metadata = metadata,
                    ThumbnailRelativePath = thumbRelative,
                    IsExistingFile = false,
                    ExistingFile = null,
                    LastModified = lastModified
                };

                await writer.WriteAsync(item, ct);
            });
        }
        finally
        {
            writer.TryComplete();
        }
    }

    private async Task ConsumeAndPersistAsync(
        ChannelReader<ImportItem> reader,
        Dictionary<string, IllustrationFile> filesByPath,
        Dictionary<string, IllustrationFile> filesByChecksum,
        ImportResult result,
        CancellationToken cancellationToken)
    {
        const int batchSize = 100;
        var processedSinceLastSave = 0;

        await foreach (var item in reader.ReadAllAsync(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var file = item.File;
            var checksum = item.Checksum;
            var metadata = item.Metadata;
            var thumbRelative = item.ThumbnailRelativePath;

            // 使用生产阶段传入的 LastModified，避免依赖 FileInfoModel 内部实现
            var lastModified = item.LastModified;

            // 先按 FilePath 在内存中查找
            filesByPath.TryGetValue(file.RelativePath, out var existingFile);

            if (existingFile is not null)
            {
                if (existingFile.Checksum == checksum)
                {
                    result.SkippedExisting++;
                    continue;
                }

                existingFile.Checksum = checksum;
                existingFile.FileSizeBytes = file.Length;
                existingFile.Width = metadata.Width;
                existingFile.Height = metadata.Height;
                existingFile.AspectRatio = metadata.Width > 0 ? (double)metadata.Width / metadata.Height : null;
                existingFile.ColorSpace = metadata.ColorSpace;
                existingFile.ThumbnailPath = thumbRelative;
                existingFile.LastModified = lastModified;
                existingFile.IsMissing = false;

                result.UpdatedFiles++;
                processedSinceLastSave++;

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

            filesByChecksum.TryGetValue(checksum, out var duplicate);

            Illustration illustration;

            if (duplicate is not null)
            {
                illustration = duplicate.Illustration;
            }
            else
            {
                illustration = new Illustration
                {
                    Id = Guid.NewGuid(),
                    Title = Path.GetFileNameWithoutExtension(file.FileName),
                    CreatedAt = lastModified,
                    UpdatedAt = lastModified,
                    Source = file.RootName,
                    IsFavorite = false
                };

                await _dbContext.Illustrations.AddAsync(illustration, cancellationToken);
                result.NewIllustrations++;
            }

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
                Width = metadata.Width,
                Height = metadata.Height,
                AspectRatio = metadata.Width > 0 ? (double)metadata.Width / metadata.Height : null,
                ColorSpace = metadata.ColorSpace,
                ThumbnailPath = thumbRelative,
                LastModified = lastModified,
                IsMissing = false
            };

            await _dbContext.IllustrationFiles.AddAsync(illustrationFile, cancellationToken);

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
}
