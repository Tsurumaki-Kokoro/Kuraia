using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using IllustrationManagerBackend.Configuration;

namespace IllustrationManagerBackend.Services.FileSystem;

public interface IDirectoryScanner
{
    IAsyncEnumerable<FileInfoModel> ScanAllRootsAsync(CancellationToken cancellationToken = default);
}

public class DirectoryScanner : IDirectoryScanner
{
    private static readonly string[] ImageExtensions = [".jpg", ".jpeg", ".png", ".webp", ".gif", ".bmp"];

    private readonly ILogger<DirectoryScanner> _logger;
    private readonly StorageRootOptions _rootOptions;
    private readonly StorageOptions _storageOptions;

    public DirectoryScanner(
        ILogger<DirectoryScanner> logger,
        IOptions<StorageRootOptions> rootOptions,
        IOptions<StorageOptions> storageOptions)
    {
        _logger = logger;
        _rootOptions = rootOptions.Value;
        _storageOptions = storageOptions.Value;
    }

    public async IAsyncEnumerable<FileInfoModel> ScanAllRootsAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        // 如果配置了 StorageRoots，则以其为准；否则退回到单 RootDirectory
        if (_rootOptions.Roots.Count > 0)
        {
            foreach (var root in _rootOptions.Roots)
            {
                await foreach (var file in ScanRootAsync(root.Name, root.RootDirectory, cancellationToken))
                {
                    yield return file;
                }
            }
        }
        else if (!string.IsNullOrWhiteSpace(_storageOptions.RootDirectory))
        {
            await foreach (var file in ScanRootAsync(_storageOptions.DefaultRootName ?? "default", _storageOptions.RootDirectory, cancellationToken))
            {
                yield return file;
            }
        }
    }

    private static async IAsyncEnumerable<FileInfoModel> ScanRootAsync(string rootName, string rootDirectory, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(rootDirectory) || !Directory.Exists(rootDirectory))
        {
            // _logger.LogWarning("Root directory {RootName} path {RootDirectory} does not exist.", rootName, rootDirectory);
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
            if (!fullPath.StartsWith(rootFullPath, StringComparison.OrdinalIgnoreCase))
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

