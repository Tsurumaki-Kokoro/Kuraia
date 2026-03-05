using System;
using System.Collections.Generic;

namespace IllustrationManagerBackend.Application.Illustrations;

public class IllustrationTagDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = null!;
    public string? Category { get; set; }
}

public class IllustrationFileSummaryDto
{
    public Guid Id { get; set; }
    public string FilePath { get; set; } = null!;
    public string FileName { get; set; } = null!;
    public string? ThumbnailPath { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public double? AspectRatio { get; set; }
}

public class IllustrationListItemDto
{
    public Guid Id { get; set; }
    public string? Title { get; set; }
    public string? Description { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public bool IsFavorite { get; set; }

    public IllustrationFileSummaryDto? MainFile { get; set; }
    public List<IllustrationTagDto> Tags { get; set; } = new();
}

public class IllustrationDetailDto
{
    public Guid Id { get; set; }
    public string? Title { get; set; }
    public string? Description { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public bool IsFavorite { get; set; }

    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public string? DeletedBy { get; set; }

    public List<IllustrationFileSummaryDto> Files { get; set; } = new();
    public List<IllustrationTagDto> Tags { get; set; } = new();
}

public class PagedResult<T>
{
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages { get; set; }
    public long TotalItems { get; set; }
    public List<T> Items { get; set; } = new();
}
