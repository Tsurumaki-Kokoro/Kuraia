using System;
using System.Collections.Generic;
using IllustrationManagerBackend.Application.Json;

namespace IllustrationManagerBackend.Application.Authors;

public class AuthorListItemDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public string? AvatarPath { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public int IllustrationCount { get; set; }
}

public class AuthorDetailDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public string? AvatarPath { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public int IllustrationCount { get; set; }
}

public class CreateAuthorRequest
{
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public string? AvatarPath { get; set; }
}

public class UpdateAuthorRequest
{
    public OptionalValue<string?> Name { get; set; }
    public OptionalValue<string?> Description { get; set; }
    public OptionalValue<string?> AvatarPath { get; set; }
}
