using System;
using System.Collections.Generic;

namespace IllustrationManagerBackend.Application.Illustrations;

public class IllustrationQueryParameters
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;

    public string? SortBy { get; set; } = "createdAt"; // createdAt, updatedAt, title, isFavorite
    public string? SortDirection { get; set; } = "desc"; // asc, desc

    public List<Guid>? TagIds { get; set; }
    public List<string>? TagNames { get; set; }
    public string? Category { get; set; }
    public bool? IsFavorite { get; set; }
    public string? Search { get; set; }

    // Soft delete filters
    public bool IncludeDeleted { get; set; }
    public bool OnlyDeleted { get; set; }
}
