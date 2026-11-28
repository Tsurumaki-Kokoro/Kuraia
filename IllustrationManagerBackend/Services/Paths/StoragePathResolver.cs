using IllustrationManagerBackend.Configuration;
using IllustrationManagerBackend.Services.Settings;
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
    private readonly StorageRootOptions _storageRootOptions;
    private readonly IRuntimeSettingsService _runtimeSettings;

    public StoragePathResolver(
        IOptions<StorageOptions> storageOptions,
        IOptions<StorageRootOptions> storageRootOptions,
        IRuntimeSettingsService runtimeSettings)
    {
        _storageOptions = storageOptions.Value;
        _storageRootOptions = storageRootOptions.Value;
        _runtimeSettings = runtimeSettings;
    }

    public IReadOnlyList<StorageRoot> GetConfiguredRoots()
    {
        var configured = _storageRootOptions.Roots
            .Where(r => !string.IsNullOrWhiteSpace(r.Name) && !string.IsNullOrWhiteSpace(r.RootDirectory))
            .Select(r =>
            {
                var (autoTag, autoPixiv) = _runtimeSettings.GetEffectiveStorageRootPolicy(
                    r.Name,
                    r.AutoTagOnImport,
                    r.AutoPixivSyncOnImport);
                return new StorageRoot
                {
                    Name = r.Name,
                    RootDirectory = r.RootDirectory,
                    ThumbnailsDirectory = r.ThumbnailsDirectory,
                    ReadOnly = r.ReadOnly,
                    SentinelFile = r.SentinelFile,
                    AutoTagOnImport = autoTag,
                    AutoPixivSyncOnImport = autoPixiv
                };
            })
            .ToList();

        if (configured.Count > 0)
        {
            return configured;
        }

        if (!string.IsNullOrWhiteSpace(_storageOptions.RootDirectory))
        {
            var rootName = string.IsNullOrWhiteSpace(_storageOptions.DefaultRootName)
                ? "default"
                : _storageOptions.DefaultRootName;
            var (autoTag, autoPixiv) = _runtimeSettings.GetEffectiveStorageRootPolicy(rootName, false, false);
            return new List<StorageRoot>
            {
                new()
                {
                    Name = rootName,
                    RootDirectory = _storageOptions.RootDirectory,
                    AutoTagOnImport = autoTag,
                    AutoPixivSyncOnImport = autoPixiv
                }
            };
        }

        return Array.Empty<StorageRoot>();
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
            var fallbackDir = ResolveRootDirectory(null);
            if (string.IsNullOrWhiteSpace(fallbackDir))
            {
                return false;
            }

            var matched = roots.FirstOrDefault(r => string.Equals(r.RootDirectory, fallbackDir, PathComparison));
            return matched != null ? IsRootOnline(matched) : Directory.Exists(fallbackDir);
        }

        var root = roots.FirstOrDefault(r => string.Equals(r.Name, rootName, StringComparison.OrdinalIgnoreCase));
        if (root != null)
        {
            return IsRootOnline(root);
        }

        if (_storageRootOptions.Roots.Count == 0)
        {
            return IsRootOnline(roots[0]);
        }

        return false;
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
        var hasMultiRoots = _storageRootOptions.Roots.Count > 0;

        if (!string.IsNullOrWhiteSpace(rootName) && hasMultiRoots)
        {
            var matched = _storageRootOptions.Roots.FirstOrDefault(r =>
                string.Equals(r.Name, rootName, StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(r.RootDirectory));

            if (matched != null)
            {
                return matched.RootDirectory;
            }
        }

        if (!hasMultiRoots)
        {
            return string.IsNullOrWhiteSpace(_storageOptions.RootDirectory)
                ? null
                : _storageOptions.RootDirectory;
        }

        if (string.IsNullOrWhiteSpace(rootName))
        {
            if (!string.IsNullOrWhiteSpace(_storageOptions.RootDirectory))
            {
                return _storageOptions.RootDirectory;
            }

            return _storageRootOptions.Roots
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

            if (!string.IsNullOrWhiteSpace(_storageOptions.RootDirectory) &&
                !candidateRoots.Contains(_storageOptions.RootDirectory, PathComparer))
            {
                candidateRoots.Add(_storageOptions.RootDirectory);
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

        string? rootDir = null;
        if (_storageRootOptions.Roots.Count > 0)
        {
            rootDir = _storageRootOptions.Roots.FirstOrDefault(r =>
                string.Equals(r.Name, rootName, StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(r.RootDirectory))?.RootDirectory;
        }
        else if (!string.IsNullOrWhiteSpace(_storageOptions.RootDirectory))
        {
            rootDir = _storageOptions.RootDirectory;
        }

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
