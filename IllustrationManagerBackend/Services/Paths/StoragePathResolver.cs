using IllustrationManagerBackend.Configuration;
using IllustrationManagerBackend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace IllustrationManagerBackend.Services.Paths;

public class StoragePathResolver : IStoragePathResolver
{
    private static readonly StringComparison PathComparison = OperatingSystem.IsLinux()
        ? StringComparison.Ordinal
        : StringComparison.OrdinalIgnoreCase;

    private static readonly StringComparer PathComparer = OperatingSystem.IsLinux()
        ? StringComparer.Ordinal
        : StringComparer.OrdinalIgnoreCase;

    private readonly StorageOptions _storageOptions;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly object _loadLock = new();
    private volatile IReadOnlyList<StorageRoot> _managedRoots = Array.Empty<StorageRoot>();
    private volatile bool _managedRootsLoaded;

    public StoragePathResolver(
        IOptions<StorageOptions> storageOptions,
        IServiceScopeFactory scopeFactory)
    {
        _storageOptions = storageOptions.Value;
        _scopeFactory = scopeFactory;
    }

    public string? GetMediaRoot()
    {
        return string.IsNullOrWhiteSpace(_storageOptions.MediaRoot)
            ? null
            : _storageOptions.MediaRoot.Trim();
    }

    public async Task ReloadManagedRootsAsync(CancellationToken cancellationToken = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var rows = await db.ManagedStorageRoots
            .AsNoTracking()
            .OrderBy(r => r.CreatedAt)
            .ToListAsync(cancellationToken);

        _managedRoots = rows.Select(r => new StorageRoot
        {
            Id = r.Id,
            Name = r.Name,
            DisplayName = r.DisplayName,
            RootDirectory = r.RootDirectory,
            ReadOnly = r.ReadOnly,
            SentinelFile = r.SentinelFile,
            AutoTagOnImport = r.AutoTagOnImport,
            AutoPixivSyncOnImport = r.AutoPixivSyncOnImport
        }).ToList();

        _managedRootsLoaded = true;
    }

    private void EnsureManagedRootsLoadedSync()
    {
        if (_managedRootsLoaded)
        {
            return;
        }

        lock (_loadLock)
        {
            if (_managedRootsLoaded)
            {
                return;
            }

            try
            {
                ReloadManagedRootsAsync(CancellationToken.None).GetAwaiter().GetResult();
            }
            catch
            {
                _managedRootsLoaded = true;
            }
        }
    }

    public IReadOnlyList<StorageRoot> GetConfiguredRoots()
    {
        EnsureManagedRootsLoadedSync();
        return _managedRoots;
    }

    public bool IsRootOnline(StorageRoot root)
    {
        if (string.IsNullOrWhiteSpace(root.RootDirectory) || !Directory.Exists(root.RootDirectory))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(root.SentinelFile))
        {
            if (!TryResolveWithinRoot(root.RootDirectory, root.SentinelFile, out var sentinelPath))
            {
                return false;
            }

            return File.Exists(sentinelPath);
        }

        return true;
    }

    public bool IsRootOnline(string? rootName)
    {
        var roots = GetConfiguredRoots();
        if (roots.Count == 0)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(rootName))
        {
            return roots.Count == 1 && IsRootOnline(roots[0]);
        }

        var root = roots.FirstOrDefault(r => string.Equals(r.Name, rootName, StringComparison.OrdinalIgnoreCase));
        if (root != null)
        {
            return IsRootOnline(root);
        }

        return roots.Count == 1 && IsRootOnline(roots[0]);
    }

    public bool IsRootReadOnly(string? rootName)
    {
        var roots = GetConfiguredRoots();
        if (roots.Count == 0)
        {
            return false;
        }

        var matched = string.IsNullOrWhiteSpace(rootName)
            ? roots[0]
            : roots.FirstOrDefault(r => string.Equals(r.Name, rootName, StringComparison.OrdinalIgnoreCase));

        return matched?.ReadOnly ?? false;
    }

    public string? ResolveRootDirectory(string? rootName)
    {
        var roots = GetConfiguredRoots();
        if (roots.Count == 0)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(rootName))
        {
            var matched = roots.FirstOrDefault(r =>
                string.Equals(r.Name, rootName, StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(r.RootDirectory));

            if (matched != null)
            {
                return matched.RootDirectory;
            }
        }

        if (string.IsNullOrWhiteSpace(rootName))
        {
            return roots
                .FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.RootDirectory))
                ?.RootDirectory;
        }

        return null;
    }

    public bool TryResolveWithinRoot(string rootDirectory, string relativePath, out string fullPath)
    {
        fullPath = string.Empty;

        if (string.IsNullOrWhiteSpace(rootDirectory) || string.IsNullOrWhiteSpace(relativePath))
        {
            return false;
        }

        var normalizedRelative = NormalizeRelativePath(relativePath);
        if (string.IsNullOrWhiteSpace(normalizedRelative) || Path.IsPathRooted(normalizedRelative))
        {
            return false;
        }

        try
        {
            var fullRoot = Path.GetFullPath(rootDirectory)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var combined = Path.GetFullPath(Path.Combine(fullRoot, normalizedRelative));

            if (!IsPathWithinRoot(combined, fullRoot))
            {
                return false;
            }

            fullPath = combined;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public string? ResolvePhysicalFilePath(
        string relativePath,
        string? preferredRootName = null,
        bool fallbackToOtherRoots = false)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            return null;
        }

        var normalizedInput = relativePath
            .Replace('\\', Path.DirectorySeparatorChar)
            .Replace('/', Path.DirectorySeparatorChar);

        if (Path.IsPathRooted(normalizedInput))
        {
            if (!fallbackToOtherRoots)
            {
                return null;
            }

            try
            {
                var fullInput = Path.GetFullPath(normalizedInput);
                foreach (var root in GetConfiguredRoots())
                {
                    var fullRoot = Path.GetFullPath(root.RootDirectory)
                        .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    if (IsPathWithinRoot(fullInput, fullRoot))
                    {
                        return fullInput;
                    }
                }
            }
            catch
            {
                return null;
            }

            return null;
        }

        var candidateRoots = new List<string>();
        var preferredRoot = ResolveRootDirectory(preferredRootName);
        if (!string.IsNullOrWhiteSpace(preferredRoot))
        {
            candidateRoots.Add(preferredRoot);
        }

        if (fallbackToOtherRoots)
        {
            foreach (var root in GetConfiguredRoots())
            {
                if (!candidateRoots.Contains(root.RootDirectory, PathComparer))
                {
                    candidateRoots.Add(root.RootDirectory);
                }
            }
        }

        string? firstSafeCandidate = null;

        foreach (var rootDir in candidateRoots)
        {
            if (!TryResolveWithinRoot(rootDir, relativePath, out var candidate))
            {
                continue;
            }

            firstSafeCandidate ??= candidate;
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return firstSafeCandidate;
    }

    public string? ResolveBrowseDirectory(string rootName, string? relativePath, out string? resolvedRootDirectory)
    {
        resolvedRootDirectory = null;

        var roots = GetConfiguredRoots();
        var rootDir = roots.FirstOrDefault(r =>
            string.Equals(r.Name, rootName, StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(r.RootDirectory))?.RootDirectory;

        if (string.IsNullOrWhiteSpace(rootDir))
        {
            return null;
        }

        string fullRoot;
        try
        {
            fullRoot = Path.GetFullPath(rootDir)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch
        {
            return null;
        }

        resolvedRootDirectory = fullRoot;

        if (string.IsNullOrWhiteSpace(relativePath) || relativePath.Trim() == "/")
        {
            return fullRoot;
        }

        return TryResolveWithinRoot(fullRoot, relativePath, out var targetDir)
            ? targetDir
            : null;
    }

    public bool TryResolveWithinMediaRoot(string? relativePath, out string fullPath)
    {
        fullPath = string.Empty;
        var mediaRoot = GetMediaRoot();
        if (string.IsNullOrWhiteSpace(mediaRoot) || !Directory.Exists(mediaRoot))
        {
            return false;
        }

        string fullMediaRoot;
        try
        {
            fullMediaRoot = Path.GetFullPath(mediaRoot)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(relativePath) || relativePath.Trim() is "/" or ".")
        {
            fullPath = fullMediaRoot;
            return true;
        }

        return TryResolveWithinRoot(fullMediaRoot, relativePath, out fullPath);
    }

    private static string NormalizeRelativePath(string relativePath)
    {
        return relativePath
            .Replace('\\', Path.DirectorySeparatorChar)
            .Replace('/', Path.DirectorySeparatorChar)
            .TrimStart(Path.DirectorySeparatorChar);
    }

    private static bool IsPathWithinRoot(string fullPath, string fullRoot)
    {
        return string.Equals(fullPath, fullRoot, PathComparison) ||
               fullPath.StartsWith(fullRoot + Path.DirectorySeparatorChar, PathComparison);
    }
}
