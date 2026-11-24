using System;
using System.Collections.Generic;

namespace IllustrationManagerBackend.Domain;

public class Author
{
    public Guid Id { get; set; }
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public string? AvatarPath { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public ICollection<IllustrationAuthor> IllustrationAuthors { get; set; } = new List<IllustrationAuthor>();
    public ICollection<AuthorExternalAccount> ExternalAccounts { get; set; } = new List<AuthorExternalAccount>();
}
