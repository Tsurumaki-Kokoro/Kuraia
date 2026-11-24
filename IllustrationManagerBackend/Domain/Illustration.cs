using System;
using System.Collections.Generic;

namespace IllustrationManagerBackend.Domain;

public class Illustration
{
    public Guid Id { get; set; }
    public string? Title { get; set; }
    public string? Description { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public string? Source { get; set; }
    public bool IsFavorite { get; set; }
    public string? Rating { get; set; }
    public DateTimeOffset? AutoTaggedAt { get; set; }

    // Soft delete
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public string? DeletedBy { get; set; }

    public ICollection<IllustrationFile> Files { get; set; } = new List<IllustrationFile>();
    public ICollection<IllustrationTag> IllustrationTags { get; set; } = new List<IllustrationTag>();
    public ICollection<IllustrationAuthor> IllustrationAuthors { get; set; } = new List<IllustrationAuthor>();
    public ICollection<IllustrationExternalSource> ExternalSources { get; set; } = new List<IllustrationExternalSource>();
    public ICollection<IllustrationInferenceLog> InferenceLogs { get; set; } = new List<IllustrationInferenceLog>();
}
