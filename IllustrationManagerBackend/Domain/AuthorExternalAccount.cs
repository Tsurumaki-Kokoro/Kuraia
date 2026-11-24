using System;

namespace IllustrationManagerBackend.Domain;

public class AuthorExternalAccount
{
    public Guid Id { get; set; }
    public Guid AuthorId { get; set; }
    public Author Author { get; set; } = null!;

    public string Platform { get; set; } = null!;
    public string ExternalUserId { get; set; } = null!;
    public string? ExternalAccount { get; set; }
    public string? DisplayName { get; set; }
    public string? ProfileUrl { get; set; }
    public DateTimeOffset? SyncedAt { get; set; }
}
