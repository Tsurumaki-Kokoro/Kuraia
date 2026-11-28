using System.Collections.Generic;

namespace IllustrationManagerBackend.Application.Storage;

public class StorageRootStatDto
{
    public string Name { get; set; } = null!;
    public string RootDirectory { get; set; } = null!;
    public int FileCount { get; set; }
    public int MissingFileCount { get; set; }
    public bool IsConfigured { get; set; }
    public bool IsOnline { get; set; } = true;
    public bool IsReadOnly { get; set; }
    public bool AutoTagOnImport { get; set; }
    public bool AutoPixivSyncOnImport { get; set; }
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
