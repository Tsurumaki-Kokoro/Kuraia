using System;

namespace IllustrationManagerBackend.Domain;

public class IllustrationAuthor
{
    public Guid IllustrationId { get; set; }
    public Illustration Illustration { get; set; } = null!;

    public Guid AuthorId { get; set; }
    public Author Author { get; set; } = null!;
}
