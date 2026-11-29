using System.Collections.Generic;

namespace IllustrationManagerBackend.Application.Storage;

public class StorageRootStatDto
{
    public Guid? Id { get; set; }
    public string Name { get; set; } = null!;
    public string DisplayName { get; set; } = string.Empty;
    public string RootDirectory { get; set; } = null!;
    public int FileCount { get; set; }
    public int MissingFileCount { get; set; }
    public bool IsConfigured { get; set; }
    public bool IsOnline { get; set; } = true;
    public bool IsReadOnly { get; set; }
    public string? SentinelFile { get; set; }
    public bool AutoTagOnImport { get; set; }
    public bool AutoPixivSyncOnImport { get; set; }
}

public class MediaDirectoryEntryDto
{
    public string Name { get; set; } = string.Empty;
    public string RelativePath { get; set; } = string.Empty;
    public string FullPath { get; set; } = string.Empty;
    public bool IsUsedByRoot { get; set; }
    public string? UsedByRootName { get; set; }
}

public class MediaBrowseResultDto
{
    public bool MediaRootConfigured { get; set; }
    public string? MediaRootPath { get; set; }
    public string CurrentPath { get; set; } = string.Empty;
    public string? ParentPath { get; set; }
    public List<MediaDirectoryEntryDto> Entries { get; set; } = new();
}

public class CreateStorageRootRequest
{
    public string Name { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string RelativePath { get; set; } = string.Empty;
    public bool ReadOnly { get; set; }
    public string? SentinelFile { get; set; }
    public bool AutoTagOnImport { get; set; }
    public bool AutoPixivSyncOnImport { get; set; }
}

public class UpdateStorageRootRequest
{
    public string DisplayName { get; set; } = string.Empty;
    public bool ReadOnly { get; set; }
    public string? SentinelFile { get; set; }
    public bool AutoTagOnImport { get; set; }
    public bool AutoPixivSyncOnImport { get; set; }
}

public class DeleteStorageRootResultDto
{
    public string Name { get; set; } = string.Empty;
    public int PurgedIllustrations { get; set; }
    public int PurgedFiles { get; set; }
    public int DeletedThumbnails { get; set; }
}

public class ScanMissingResultDto
{
    public int TotalScanned { get; set; }
    public int NewlyMissing { get; set; }
    public int NewlyFound { get; set; }
}

public class BrowseEntryDto
{
    public string Name { get; set; } = null!;
    public string RelativePath { get; set; } = null!;
    public bool IsDirectory { get; set; }
    public bool HasIllustration { get; set; }
    public long? FileSizeBytes { get; set; }
}

public class BrowseResultDto
{
    public string RootName { get; set; } = null!;
    public string Path { get; set; } = null!;
    public List<BrowseEntryDto> Entries { get; set; } = new();
}
