using System;
using System.Collections.Generic;

namespace IllustrationManagerBackend.Application.Duplicates;

public class DuplicateIllustrationDto
{
    public Guid FileId { get; set; }
    public Guid IllustrationId { get; set; }
    public string? Title { get; set; }
    public string FileName { get; set; } = null!;
    public string FilePath { get; set; } = null!;
    public long FileSizeBytes { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public string? ThumbnailPath { get; set; }
    public DateTimeOffset LastModified { get; set; }
    public bool IsMissing { get; set; }
    public string? Source { get; set; }
}

public class DuplicateGroupDto
{
    public string Checksum { get; set; } = null!;
    public int Count { get; set; }
    public long TotalSizeBytes { get; set; }
    public List<DuplicateIllustrationDto> Files { get; set; } = new();
}

public class ResolveDuplicatesRequest
{
    // "earliest" | "latest" | "shortest-path" | "longest-path" | "keep-file"
    public string Strategy { get; set; } = "earliest";
    public List<string>? Checksums { get; set; }
    public Guid? KeepFileId { get; set; }
    public string? PreferredPathPrefix { get; set; }
    public bool DeletePhysicalFiles { get; set; } = false;
}

public class DuplicateQueryParameters
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string SortBy { get; set; } = "count";
}

public class DuplicatePageResponseDto
{
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages { get; set; }
    public int TotalGroups { get; set; }
    public long TotalRedundantFiles { get; set; }
    public long TotalReclaimableBytes { get; set; }
    public DateTimeOffset? LastScannedAt { get; set; }
    public bool IsScanning { get; set; }
    public List<DuplicateGroupDto> Items { get; set; } = new();
}

public class DuplicateScanResultDto
{
    public int GroupsFound { get; set; }
    public long RedundantFiles { get; set; }
    public long ReclaimableBytes { get; set; }
    public DateTimeOffset ScannedAt { get; set; }
}

public class ResolveDuplicatesResultDto
{
    public int GroupsProcessed { get; set; }
    public int FilesRemoved { get; set; }
    public int PhysicalFilesDeleted { get; set; }
    public int PhysicalFilesFailed { get; set; }
    public int EmptyIllustrationsTrashed { get; set; }
    public long ReclaimedBytes { get; set; }
}
