using System.Collections.Concurrent;
using System.Text.Json.Serialization;
using System.Threading.Channels;
using IllustrationManagerBackend.Domain;
using IllustrationManagerBackend.Infrastructure.Persistence;
using IllustrationManagerBackend.Services.FileSystem;
using IllustrationManagerBackend.Services.Images;
using IllustrationManagerBackend.Services.Jobs;
using IllustrationManagerBackend.Services.Paths;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IllustrationManagerBackend.Application.Import;

public sealed class RunImportJobRequest
{
    public List<string>? TargetRoots { get; set; }
}

public class ImportFileError
{
    public string FilePath { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
}

public class ImportResult
{
    public int NewIllustrations { get; set; }
    public int NewFiles { get; set; }
    public int UpdatedFiles { get; set; }
    public int SkippedExisting { get; set; }
    public int FailedFiles { get; set; }
    public int AutoTagQueuedCount { get; set; }
    public int AutoPixivSyncQueuedCount { get; set; }
    public List<ImportFileError> Errors { get; set; } = new();

    [JsonIgnore]
    public Dictionary<string, List<Guid>> NewIllustrationIdsByRoot { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

// 供生产者阶段只读快速比对的文件快照，避免跨线程访问 DbContext 实体
internal sealed record ExistingFileSnapshot(
    long FileSizeBytes,
    DateTimeOffset LastModified,
    bool IsMissing,
    string? ThumbnailPath);

// 表示一个已完成 I/O 和图像处理、可以写入数据库的导入项
internal sealed class ImportItem
{
    public required FileInfoModel File { get; init; }
    public required string SourcePath { get; init; }
    public required string Checksum { get; init; }
    public required ImageMetadata Metadata { get; init; }
    public required string ThumbnailRelativePath { get; init; }
    public required DateTimeOffset LastModified { get; init; }
}

public class IllustrationImportService
{
    private const int MaxRecordedErrors = 50;

    private readonly AppDbContext _dbContext;
    private readonly IDirectoryScanner _directoryScanner;
    private readonly IFileHashService _fileHashService;
    private readonly IImageMetadataService _imageMetadataService;
    private readonly IThumbnailPathService _thumbnailPathService;
    private readonly ILogger<IllustrationImportService> _logger;

    public IllustrationImportService(
        AppDbContext dbContext,
        IDirectoryScanner directoryScanner,
        IFileHashService fileHashService,
        IImageMetadataService imageMetadataService,
        IThumbnailPathService thumbnailPathService,
        ILogger<IllustrationImportService> logger)
    {
        _dbContext = dbContext;
        _directoryScanner = directoryScanner;
        _fileHashService = fileHashService;
        _imageMetadataService = imageMetadataService;
        _thumbnailPathService = thumbnailPathService;
        _logger = logger;
    }

    public Task<ImportResult> ImportAllAsync(CancellationToken cancellationToken = default)
        => ImportAllAsync(null, null, cancellationToken);

    public Task<ImportResult> ImportAllAsync(
        IJobProgressReporter? progressReporter,
        CancellationToken cancellationToken = default)
        => ImportAllAsync(null, progressReporter, cancellationToken);

    public async Task<ImportResult> ImportAllAsync(
        IReadOnlyCollection<string>? targetRoots,
        IJobProgressReporter? progressReporter,
        CancellationToken cancellationToken = default)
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

            var filesByLocation = existingFilesList
                .GroupBy(f => BuildLocationKey(f.RootName, f.FilePath))
                .ToDictionary(g => g.Key, g => g.First());

            var filesByChecksum = existingFilesList
                .Where(f => !string.IsNullOrEmpty(f.Checksum))
                .GroupBy(f => f.Checksum)
                .ToDictionary(g => g.Key, g => g.First());

            var existingSnapshots = filesByLocation.ToDictionary(
                kvp => kvp.Key,
                kvp => new ExistingFileSnapshot(
                    kvp.Value.FileSizeBytes,
                    kvp.Value.LastModified,
                    kvp.Value.IsMissing,
                    kvp.Value.ThumbnailPath));

            // 有界 Channel，用于连接生产者（I/O + 图像处理）和消费者（DbContext 批量写入）
            const int channelCapacity = 500;
            var channel = Channel.CreateBounded<ImportItem>(new BoundedChannelOptions(channelCapacity)
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleReader = true,
                SingleWriter = false
            });

            var errorSamples = new ConcurrentQueue<ImportFileError>();
            int totalFiles = 0;
            int processedCount = 0;
            int succeededCount = 0;
            int fastSkipped = 0;
            int failedCount = 0;

            void ReportProgressSnapshot(string? label, bool force = false)
            {
                if (progressReporter == null) return;
                var total = Volatile.Read(ref totalFiles);
                var processed = Volatile.Read(ref processedCount);
                var succeeded = Volatile.Read(ref succeededCount);
                var failed = Volatile.Read(ref failedCount);
                var skipped = Volatile.Read(ref fastSkipped);
                _ = progressReporter.ReportAsync(
                    new JobProgressSnapshot(total, processed, succeeded, failed, skipped, label),
                    force,
                    cancellationToken);
            }

            // 消费者：单线程读取 Channel，更新内存索引并批量 SaveChanges
            var consumerTask = ConsumeAndPersistAsync(
                channel.Reader,
                filesByLocation,
                filesByChecksum,
                result,
                label =>
                {
                    Interlocked.Increment(ref processedCount);
                    Interlocked.Increment(ref succeededCount);
                    ReportProgressSnapshot(label);
                },
                cancellationToken);

            // 生产者：并行扫描目录、快速增量跳过、计算 checksum、生成缩略图与元数据，然后写入 Channel
            var producerTask = ProduceImportItemsAsync(
                targetRoots,
                channel.Writer,
                existingSnapshots,
                count =>
                {
                    Volatile.Write(ref totalFiles, count);
                    ReportProgressSnapshot(null, force: true);
                },
                label =>
                {
                    Interlocked.Increment(ref fastSkipped);
                    Interlocked.Increment(ref processedCount);
                    ReportProgressSnapshot(label);
                },
                (filePath, reason) =>
                {
                    Interlocked.Increment(ref processedCount);
                    var currentFailures = Interlocked.Increment(ref failedCount);
                    if (currentFailures <= MaxRecordedErrors)
                    {
                        errorSamples.Enqueue(new ImportFileError
                        {
                            FilePath = filePath,
                            Reason = reason
                        });
                    }
                    ReportProgressSnapshot(filePath);
                },
                cancellationToken);

            await Task.WhenAll(producerTask, consumerTask);

            result.SkippedExisting += fastSkipped;
            result.FailedFiles = failedCount;
            result.Errors = errorSamples.Take(MaxRecordedErrors).ToList();

            if (progressReporter != null)
            {
                await progressReporter.ReportAsync(
                    new JobProgressSnapshot(
                        totalFiles,
                        processedCount,
                        result.NewFiles + result.UpdatedFiles,
                        result.FailedFiles,
                        result.SkippedExisting,
                        null),
                    force: true,
                    cancellationToken);
            }
        }
        finally
        {
            _dbContext.ChangeTracker.AutoDetectChangesEnabled = previousAutoDetect;
        }

        return result;
    }

    private async Task ProduceImportItemsAsync(
        IReadOnlyCollection<string>? targetRoots,
        ChannelWriter<ImportItem> writer,
        IReadOnlyDictionary<string, ExistingFileSnapshot> existingSnapshots,
        Action<int> onDiscovered,
        Action<string> onFastSkip,
        Action<string, string> onFileError,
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
            await foreach (var file in _directoryScanner.ScanRootsAsync(targetRoots, cancellationToken))
            {
                files.Add(file);
            }

            onDiscovered(files.Count);

            await Parallel.ForEachAsync(files, parallelOptions, async (file, ct) =>
            {
                ct.ThrowIfCancellationRequested();

                var sourcePath = Path.Combine(file.RootDirectory,
                    file.RelativePath.Replace('/', Path.DirectorySeparatorChar));

                try
                {
                    if (!File.Exists(sourcePath))
                    {
                        return;
                    }

                    var lastModified = File.GetLastWriteTimeUtc(sourcePath);

                    if (CanFastSkip(file, lastModified, existingSnapshots))
                    {
                        onFastSkip(file.RelativePath);
                        return;
                    }

                    var checksum = await _fileHashService.ComputeChecksumAsync(sourcePath, ct);

                    // 这里不访问 DbContext，仅做 I/O 和计算
                    var (metadata, thumbRelative) = await _imageMetadataService.ProcessImageAsync(file, ct);

                    var item = new ImportItem
                    {
                        File = file,
                        SourcePath = sourcePath,
                        Checksum = checksum,
                        Metadata = metadata,
                        ThumbnailRelativePath = thumbRelative,
                        LastModified = lastModified
                    };

                    await writer.WriteAsync(item, ct);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to process import file {RelativePath}", file.RelativePath);
                    onFileError(file.RelativePath, ex.Message);
                }
            });
        }
        finally
        {
            writer.TryComplete();
        }
    }

    private bool CanFastSkip(
        FileInfoModel file,
        DateTimeOffset lastModified,
        IReadOnlyDictionary<string, ExistingFileSnapshot> existingSnapshots)
    {
        if (!existingSnapshots.TryGetValue(BuildLocationKey(file.RootName, file.RelativePath), out var snap))
        {
            return false;
        }

        if (snap.IsMissing ||
            snap.FileSizeBytes != file.Length ||
            Math.Abs((lastModified - snap.LastModified).TotalSeconds) >= 1.0 ||
            string.IsNullOrWhiteSpace(snap.ThumbnailPath))
        {
            return false;
        }

        try
        {
            var thumbPhysical = _thumbnailPathService.GetPhysicalPath(snap.ThumbnailPath);
            var thumbInfo = new FileInfo(thumbPhysical);
            return thumbInfo.Exists && thumbInfo.Length > 0;
        }
        catch
        {
            return false;
        }
    }

    private async Task ConsumeAndPersistAsync(
        ChannelReader<ImportItem> reader,
        Dictionary<string, IllustrationFile> filesByLocation,
        Dictionary<string, IllustrationFile> filesByChecksum,
        ImportResult result,
        Action<string> onItemConsumed,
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
            var lastModified = item.LastModified;
            var aspectRatio = metadata.Width > 0 && metadata.Height > 0
                ? (double)metadata.Width / metadata.Height
                : (double?)null;

            var locationKey = BuildLocationKey(file.RootName, file.RelativePath);

            // 先按 (RootName, FilePath) 在内存中查找
            filesByLocation.TryGetValue(locationKey, out var existingFile);

            if (existingFile is not null)
            {
                if (existingFile.Checksum == checksum)
                {
                    var needsRepair = existingFile.IsMissing ||
                                      !string.Equals(existingFile.ThumbnailPath, thumbRelative, StringComparison.Ordinal);

                    if (!needsRepair)
                    {
                        result.SkippedExisting++;
                        onItemConsumed(file.RelativePath);
                        continue;
                    }

                    existingFile.ThumbnailPath = thumbRelative;
                    existingFile.LastModified = lastModified;
                    existingFile.IsMissing = false;
                    result.UpdatedFiles++;
                    processedSinceLastSave++;
                    onItemConsumed(file.RelativePath);

                    if (processedSinceLastSave >= batchSize)
                    {
                        _dbContext.ChangeTracker.DetectChanges();
                        await _dbContext.SaveChangesAsync(cancellationToken);
                        processedSinceLastSave = 0;
                    }

                    continue;
                }

                existingFile.RootName = file.RootName;
                existingFile.Checksum = checksum;
                existingFile.FileSizeBytes = file.Length;
                existingFile.Width = metadata.Width;
                existingFile.Height = metadata.Height;
                existingFile.AspectRatio = aspectRatio;
                existingFile.ColorSpace = metadata.ColorSpace;
                existingFile.ThumbnailPath = thumbRelative;
                existingFile.LastModified = lastModified;
                existingFile.IsMissing = false;

                result.UpdatedFiles++;
                processedSinceLastSave++;
                onItemConsumed(file.RelativePath);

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

                if (!result.NewIllustrationIdsByRoot.TryGetValue(file.RootName, out var rootIds))
                {
                    rootIds = new List<Guid>();
                    result.NewIllustrationIdsByRoot[file.RootName] = rootIds;
                }
                rootIds.Add(illustration.Id);
            }

            var illustrationFile = new IllustrationFile
            {
                Id = Guid.NewGuid(),
                Illustration = illustration,
                IllustrationId = illustration.Id,
                RootName = file.RootName,
                FilePath = file.RelativePath,
                FileName = file.FileName,
                FileExtension = file.Extension,
                FileSizeBytes = file.Length,
                Checksum = checksum,
                HashAlgorithm = "SHA256",
                Width = metadata.Width,
                Height = metadata.Height,
                AspectRatio = aspectRatio,
                ColorSpace = metadata.ColorSpace,
                ThumbnailPath = thumbRelative,
                LastModified = lastModified,
                IsMissing = false
            };

            await _dbContext.IllustrationFiles.AddAsync(illustrationFile, cancellationToken);

            filesByLocation[locationKey] = illustrationFile;
            if (!string.IsNullOrEmpty(checksum))
            {
                filesByChecksum[checksum] = illustrationFile;
            }

            result.NewFiles++;
            processedSinceLastSave++;
            onItemConsumed(file.RelativePath);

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

    private static string BuildLocationKey(string? rootName, string filePath)
    {
        var normalizedRoot = string.IsNullOrWhiteSpace(rootName)
            ? "local-default"
            : rootName.Trim().ToLowerInvariant();
        return $"{normalizedRoot}::{filePath}";
    }
}
