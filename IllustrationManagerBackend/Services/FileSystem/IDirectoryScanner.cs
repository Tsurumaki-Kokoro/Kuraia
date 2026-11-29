using System.Collections.Generic;
using System.Runtime.CompilerServices;
using IllustrationManagerBackend.Services.Paths;
using Microsoft.Extensions.Logging;

namespace IllustrationManagerBackend.Services.FileSystem;

public interface IDirectoryScanner
{
    IAsyncEnumerable<FileInfoModel> ScanAllRootsAsync(CancellationToken cancellationToken = default);
    IAsyncEnumerable<FileInfoModel> ScanRootsAsync(
        IReadOnlyCollection<string>? targetRoots,
        CancellationToken cancellationToken = default);
}

public class DirectoryScanner : IDirectoryScanner
{
    private static readonly string[] ImageExtensions = [".jpg", ".jpeg", ".png", ".webp", ".gif", ".bmp"];
    private static readonly StringComparison PathComparison = OperatingSystem.IsLinux()
        ? StringComparison.Ordinal
        : StringComparison.OrdinalIgnoreCase;

    private readonly ILogger<DirectoryScanner> _logger;
    private readonly IStoragePathResolver _storagePathResolver;

    public DirectoryScanner(
        ILogger<DirectoryScanner> logger,
        IStoragePathResolver storagePathResolver)
    {
        _logger = logger;
        _storagePathResolver = storagePathResolver;
    }

    public IAsyncEnumerable<FileInfoModel> ScanAllRootsAsync(CancellationToken cancellationToken = default)
        => ScanRootsAsync(null, cancellationToken);

    public async IAsyncEnumerable<FileInfoModel> ScanRootsAsync(
        IReadOnlyCollection<string>? targetRoots,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        HashSet<string>? filter = targetRoots is { Count: > 0 }
            ? targetRoots.Where(r => !string.IsNullOrWhiteSpace(r))
                .Select(r => r.Trim())
                .ToHashSet(StringComparer.OrdinalIgnoreCase)
            : null;

        foreach (var root in _storagePathResolver.GetConfiguredRoots())
        {
            if (filter != null && !filter.Contains(root.Name))
            {
                continue;
            }

            if (!_storagePathResolver.IsRootOnline(root))
            {
                _logger.LogWarning("Skipping offline storage root {RootName} at {RootDirectory}.", root.Name, root.RootDirectory);
                continue;
            }

            await foreach (var file in ScanRootAsync(root.Name, root.RootDirectory, cancellationToken))
            {
                yield return file;
            }
        }
    }

    private static async IAsyncEnumerable<FileInfoModel> ScanRootAsync(string rootName, string rootDirectory, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(rootDirectory) || !Directory.Exists(rootDirectory))
        {
            yield break;
        }

        // 遍历时只读，不做任何写操作
        var rootDirInfo = new DirectoryInfo(rootDirectory);
        var rootFullPath = rootDirInfo.FullName.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        foreach (var file in rootDirInfo.EnumerateFiles("*", SearchOption.AllDirectories))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!IsImageFile(file.Extension))
                continue;

            var fullPath = file.FullName;
            if (!fullPath.StartsWith(rootFullPath, PathComparison))
            {
                continue;
            }

            var relativePath = fullPath[rootFullPath.Length..]
                .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            var model = new FileInfoModel(
                rootName,
                rootFullPath,
                relativePath.Replace(Path.DirectorySeparatorChar, '/'),
                file.Name,
                file.Extension,
                file.Length);

            yield return model;

            // 轻微异步让出线程，避免长时间阻塞
            await Task.Yield();
        }
    }

    private static bool IsImageFile(string extension)
    {
        if (string.IsNullOrWhiteSpace(extension)) return false;
        return ImageExtensions.Contains(extension.ToLowerInvariant());
    }
}

