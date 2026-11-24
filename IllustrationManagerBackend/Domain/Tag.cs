using System;
using System.Collections.Generic;

namespace IllustrationManagerBackend.Domain;

public class Tag
{
    public Guid Id { get; set; }
    public string Name { get; set; } = null!;
    public string NormalizedName { get; set; } = null!;
    public string? Category { get; set; }
    public string? DisplayNamesJson { get; set; }

    public ICollection<IllustrationTag> IllustrationTags { get; set; } = new List<IllustrationTag>();
}

