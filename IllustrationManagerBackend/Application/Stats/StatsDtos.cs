using System.Collections.Generic;

namespace IllustrationManagerBackend.Application.Stats;

public class StatsDto
{
    public BasicCountsDto BasicCounts { get; set; } = new();
    public List<TagUsageDto> TopTags { get; set; } = new();
    public Dictionary<string, List<TagUsageDto>> TopTagsBySource { get; set; } = new();
    public List<TagCategoryCountDto> TagCategoryCounts { get; set; } = new();
    public List<AuthorUsageDto> TopAuthors { get; set; } = new();
    public FileStatsDto FileStats { get; set; } = new();
}

public class BasicCountsDto
{
    public long TotalIllustrations { get; set; }
    public long ActiveIllustrations { get; set; }
    public long TotalFiles { get; set; }
    public long FavoriteCount { get; set; }
    public long DeletedCount { get; set; }
    public long MissingFileCount { get; set; }
    public long UntaggedCount { get; set; }
    public long UnattributedCount { get; set; }
    public long DuplicateGroupCount { get; set; }
    public long DuplicateFileCount { get; set; }
}

public class TagUsageDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = null!;
    public string? Category { get; set; }
    public string? DisplayNamesJson { get; set; }
    public int UsageCount { get; set; }
    public int AiUsageCount { get; set; }
    public int PixivUsageCount { get; set; }
    public int ManualUsageCount { get; set; }
}

public class AuthorUsageDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = null!;
    public int IllustrationCount { get; set; }
}

public class FileStatsDto
{
    public List<FileExtensionStatDto> ByExtension { get; set; } = new();
    public double? AverageWidth { get; set; }
    public double? AverageHeight { get; set; }
}

public class FileExtensionStatDto
{
    public string Extension { get; set; } = null!;
    public int Count { get; set; }
    public long TotalSizeBytes { get; set; }
}

public class TagCategoryCountDto
{
    public string? Category { get; set; }
    public int Count { get; set; }
}
