using IllustrationManagerBackend.Domain;
using Microsoft.EntityFrameworkCore;

namespace IllustrationManagerBackend.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Illustration> Illustrations => Set<Illustration>();
    public DbSet<IllustrationFile> IllustrationFiles => Set<IllustrationFile>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<IllustrationTag> IllustrationTags => Set<IllustrationTag>();
    public DbSet<Author> Authors => Set<Author>();
    public DbSet<IllustrationAuthor> IllustrationAuthors => Set<IllustrationAuthor>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<IllustrationTag>()
            .HasKey(it => new { it.IllustrationId, it.TagId });

        modelBuilder.Entity<IllustrationTag>()
            .HasOne(it => it.Illustration)
            .WithMany(i => i.IllustrationTags)
            .HasForeignKey(it => it.IllustrationId);

        modelBuilder.Entity<IllustrationTag>()
            .HasOne(it => it.Tag)
            .WithMany(t => t.IllustrationTags)
            .HasForeignKey(it => it.TagId);

        modelBuilder.Entity<Tag>()
            .HasIndex(t => t.Name)
            .IsUnique();

        modelBuilder.Entity<IllustrationFile>()
            .Property(f => f.HashAlgorithm)
            .HasDefaultValue("SHA256");

        modelBuilder.Entity<IllustrationFile>()
            .HasIndex(f => f.Checksum);

        modelBuilder.Entity<IllustrationFile>()
            .HasIndex(f => f.FilePath)
            .IsUnique();

        modelBuilder.Entity<IllustrationAuthor>()
            .HasKey(ia => new { ia.IllustrationId, ia.AuthorId });

        modelBuilder.Entity<IllustrationAuthor>()
            .HasOne(ia => ia.Illustration)
            .WithMany(i => i.IllustrationAuthors)
            .HasForeignKey(ia => ia.IllustrationId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<IllustrationAuthor>()
            .HasOne(ia => ia.Author)
            .WithMany(a => a.IllustrationAuthors)
            .HasForeignKey(ia => ia.AuthorId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Author>()
            .HasIndex(a => a.Name)
            .IsUnique();
    }
}
