using System;
using System.Collections.Generic;

namespace Kuraia.Backend.Application.Illustrations;

public class IllustrationTagDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = null!;
    public string? Category { get; set; }
    public string? Source { get; set; }
    public float? Confidence { get; set; }
    public string? DisplayNamesJson { get; set; }
}

public class IllustrationExternalSourceDto
{
    public Guid Id { get; set; }
    public string Platform { get; set; } = null!;
    public string ExternalId { get; set; } = null!;
    public int? PageIndex { get; set; }
    public string? SourceUrl { get; set; }
    public string? OriginalTitle { get; set; }
    public string? OriginalCaption { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public int? XRestrict { get; set; }
    public string SyncStatus { get; set; } = "pending";
    public DateTimeOffset? SyncedAt { get; set; }
}

public class IllustrationRelatedPageDto
{
    public Guid IllustrationId { get; set; }
    public Guid? MainFileId { get; set; }
    public string? Title { get; set; }
    public int? PageIndex { get; set; }
    public string? FileName { get; set; }
    public bool IsCurrent { get; set; }
}

public class IllustrationAuthorDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = null!;
    public string? AvatarPath { get; set; }
}

public class IllustrationFileSummaryDto
{
    public Guid Id { get; set; }
    public string RootName { get; set; } = "local-default";
    public string FilePath { get; set; } = null!;
    public string FileName { get; set; } = null!;
    public string? ThumbnailPath { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public double? AspectRatio { get; set; }
    public long FileSizeBytes { get; set; }
    public string FileExtension { get; set; } = null!;
    public bool IsMissing { get; set; }
}

public class IllustrationListItemDto
{
    public Guid Id { get; set; }
    public string? Title { get; set; }
    public string? Description { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public bool IsFavorite { get; set; }
    public string? Rating { get; set; }
    public DateTimeOffset? AutoTaggedAt { get; set; }

    public IllustrationFileSummaryDto? MainFile { get; set; }
    public List<IllustrationTagDto> Tags { get; set; } = new();
    public List<IllustrationAuthorDto> Authors { get; set; } = new();
}

public class IllustrationDetailDto
{
    public Guid Id { get; set; }
    public string? Title { get; set; }
    public string? Description { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public bool IsFavorite { get; set; }
    public string? Rating { get; set; }
    public DateTimeOffset? AutoTaggedAt { get; set; }

    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public string? DeletedBy { get; set; }

    public List<IllustrationFileSummaryDto> Files { get; set; } = new();
    public List<IllustrationTagDto> Tags { get; set; } = new();
    public List<IllustrationAuthorDto> Authors { get; set; } = new();
    public List<IllustrationExternalSourceDto> ExternalSources { get; set; } = new();
    public List<IllustrationRelatedPageDto> RelatedPages { get; set; } = new();
}

public class PagedResult<T>
{
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages { get; set; }
    public long TotalItems { get; set; }
    public List<T> Items { get; set; } = new();
}

public class IllustrationTimelineItemDto
{
    public Guid Id { get; set; }
    public bool IsFavorite { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public int TotalTagCount { get; set; }
    public IllustrationTimelineFileDto? MainFile { get; set; }
    public List<IllustrationTimelineTagDto> Tags { get; set; } = new();
}

public class IllustrationTimelineFileDto
{
    public Guid Id { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public double? AspectRatio { get; set; }
}

public class IllustrationTimelineTagDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = null!;
    public string? Category { get; set; }
    public string? Source { get; set; }
    public float? Confidence { get; set; }
    public string? DisplayNamesJson { get; set; }
}

public class IllustrationTimelineDayDto
{
    public string Day { get; set; } = null!; // e.g. "2026-01-31"
    public List<IllustrationTimelineItemDto> List { get; set; } = new();
}

public class IllustrationTimelineExtraDto
{
    // Key: day boundary ISO string (e.g. "2026-01-31T16:00:00.000Z"), Value: aggregated info
    public Dictionary<string, IllustrationTimelineExtraDayInfoDto> Days { get; set; } = new();
}

public class IllustrationTimelineExtraDayInfoDto
{
    public int Count { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public DateTimeOffset M { get; set; }
}

public class IllustrationTimelineDuplicateFilesDto
{
    // Key: checksum/hash, Value: list of illustration IDs
    public Dictionary<string, List<Guid>> DuplicateFiles { get; set; } = new();
}

public class IllustrationTimelineResultDto
{
    public List<IllustrationTimelineDayDto> Result { get; set; } = new();
    public IllustrationTimelineExtraDto Extra { get; set; } = new();
    public IllustrationTimelineDuplicateFilesDto DuplicateFiles { get; set; } = new();
}

public class IllustrationTimelineWindowDto
{
    public List<IllustrationTimelineWindowMonthDto> Months { get; set; } = new();
    public List<IllustrationTimelineDayDto> Result { get; set; } = new();
    public IllustrationTimelineExtraDto Extra { get; set; } = new();
    public IllustrationTimelineDuplicateFilesDto DuplicateFiles { get; set; } = new();
    public int? NextCursorYear { get; set; }
    public int? NextCursorMonth { get; set; }
    public bool HasMore { get; set; }
    public bool HasOlder { get; set; }
    public DateTimeOffset? OlderCursorCreatedAt { get; set; }
    public Guid? OlderCursorId { get; set; }
    public bool HasNewer { get; set; }
    public DateTimeOffset? NewerCursorCreatedAt { get; set; }
    public Guid? NewerCursorId { get; set; }
}

public class IllustrationTimelineWindowMonthDto
{
    public int Year { get; set; }
    public int Month { get; set; }
    public int Count { get; set; }
}

public class IllustrationTimelineIndexDto
{
    public long TotalItems { get; set; }
    public List<IllustrationTimelineYearIndexDto> Years { get; set; } = new();
    public List<IllustrationTimelineMemoryDto> Memories { get; set; } = new();
}

public class IllustrationTimelineYearIndexDto
{
    public int Year { get; set; }
    public int Count { get; set; }
    public Guid? CoverFileId { get; set; }
    public List<IllustrationTimelineMonthIndexDto> Months { get; set; } = new();
}

public class IllustrationTimelineMonthIndexDto
{
    public int Month { get; set; }
    public int Count { get; set; }
    public Guid? CoverFileId { get; set; }
}

public class IllustrationTimelineMemoryDto
{
    public string Label { get; set; } = null!;
    public int Year { get; set; }
    public DateTimeOffset Date { get; set; }
    public int Count { get; set; }
    public List<Guid> CoverFileIds { get; set; } = new();
}
