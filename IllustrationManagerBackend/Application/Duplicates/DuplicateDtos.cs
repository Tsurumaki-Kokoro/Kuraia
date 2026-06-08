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
}

public class DuplicateGroupDto
{
    public string Checksum { get; set; } = null!;
    public int Count { get; set; }
    public long TotalSizeBytes { get; set; }
    public List<DuplicateIllustrationDto> Files { get; set; } = new();
}
