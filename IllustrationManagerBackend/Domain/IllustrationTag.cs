using System;

namespace IllustrationManagerBackend.Domain;

public class IllustrationTag
{
    public Guid IllustrationId { get; set; }
    public Illustration Illustration { get; set; } = null!;

    public Guid TagId { get; set; }
    public Tag Tag { get; set; } = null!;
}

