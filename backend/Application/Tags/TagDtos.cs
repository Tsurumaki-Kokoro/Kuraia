using System;
using Kuraia.Backend.Application.Json;

namespace Kuraia.Backend.Application.Tags;

public class TagListItemDto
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

public class TagQueryParameters
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string? Search { get; set; }
    public string? Category { get; set; }
    public string? Source { get; set; } // "ai" | "pixiv" | "manual"
    public bool? UntranslatedOnly { get; set; }
    public string? SortBy { get; set; } = "name";
    public string? SortDirection { get; set; } = "asc";
    public List<Guid>? Ids { get; set; }
}

public class CreateTagRequest
{
    public string Name { get; set; } = null!;
    public string? Category { get; set; }
    public string? DisplayNamesJson { get; set; }
}

public class UpdateTagRequest
{
    public OptionalValue<string?> Name { get; set; }
    public OptionalValue<string?> Category { get; set; }
    public OptionalValue<string?> DisplayNamesJson { get; set; }
}
