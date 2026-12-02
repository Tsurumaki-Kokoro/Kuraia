namespace Kuraia.Backend.Application.Illustrations;

public class IllustrationQueryParameters
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;

    public string? SortBy { get; set; } = "createdAt"; // createdAt, updatedAt, title, isFavorite
    public string? SortDirection { get; set; } = "desc"; // asc, desc

    public List<Guid>? TagIds { get; set; }
    public List<string>? TagNames { get; set; }
    public string? TagMatchMode { get; set; } // "all" | "any"
    public string? TagSource { get; set; } // "ai" | "pixiv" | "manual"
    public List<Guid>? ExcludeTagIds { get; set; }
    public string? Category { get; set; }
    public bool? IsFavorite { get; set; }
    public string? Search { get; set; }

    public List<Guid>? AuthorIds { get; set; }
    public List<string>? AuthorNames { get; set; }
    public string? Source { get; set; }
    public bool? HasMissingFiles { get; set; }
    public bool? HasDuplicates { get; set; }
    public bool? Untagged { get; set; }
    public bool? Unattributed { get; set; }
    public string? Rating { get; set; } // "general" | "sensitive" | "questionable" | "explicit" | "unrated"
    public bool? ExcludeExplicit { get; set; }
    public bool? AutoTagged { get; set; }
    public string? PixivSyncStatus { get; set; } // "synced" | "unsynced" | "deleted_on_source" | "failed" | "not_matched"
    public string? Orientation { get; set; } // "landscape" | "portrait" | "square"
    public int? MinLongEdge { get; set; }
    public int? MaxLongEdge { get; set; }
    public int? MinWidth { get; set; }
    public int? MinHeight { get; set; }
    public List<string>? Extensions { get; set; }
    public bool? HasMultipleFiles { get; set; }

    // Soft delete filters
    public bool IncludeDeleted { get; set; }
    public bool OnlyDeleted { get; set; }

    // 时间线分页使用的时间游标：从哪一年哪一月开始向前取
    public int? FromYear { get; set; }
    public int? FromMonth { get; set; }
    public int? CursorYear { get; set; }
    public int? CursorMonth { get; set; }
    public int? TakeMonths { get; set; }
    public string? Direction { get; set; } // "older" | "newer"
    public DateTimeOffset? CursorCreatedAt { get; set; }
    public Guid? CursorId { get; set; }
    public int? Limit { get; set; }
}
