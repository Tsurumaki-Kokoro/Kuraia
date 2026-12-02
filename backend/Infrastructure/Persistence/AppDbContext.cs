using Kuraia.Backend.Domain;
using Microsoft.EntityFrameworkCore;

namespace Kuraia.Backend.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public static string JsonbAsText(string? value) => value ?? string.Empty;

    public DbSet<Illustration> Illustrations => Set<Illustration>();
    public DbSet<IllustrationFile> IllustrationFiles => Set<IllustrationFile>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<IllustrationTag> IllustrationTags => Set<IllustrationTag>();
    public DbSet<Author> Authors => Set<Author>();
    public DbSet<IllustrationAuthor> IllustrationAuthors => Set<IllustrationAuthor>();
    public DbSet<IllustrationInferenceLog> IllustrationInferenceLogs => Set<IllustrationInferenceLog>();
    public DbSet<IllustrationExternalSource> IllustrationExternalSources => Set<IllustrationExternalSource>();
    public DbSet<AuthorExternalAccount> AuthorExternalAccounts => Set<AuthorExternalAccount>();
    public DbSet<BackgroundJob> BackgroundJobs => Set<BackgroundJob>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();
    public DbSet<LibraryInitializationRun> LibraryInitializationRuns => Set<LibraryInitializationRun>();
    public DbSet<LibraryInitializationItem> LibraryInitializationItems => Set<LibraryInitializationItem>();
    public DbSet<ManagedStorageRoot> ManagedStorageRoots => Set<ManagedStorageRoot>();
    public DbSet<DuplicateGroupSnapshot> DuplicateGroupSnapshots => Set<DuplicateGroupSnapshot>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasDbFunction(
                typeof(AppDbContext).GetMethod(nameof(JsonbAsText), new[] { typeof(string) })!)
            .HasName("concat")
            .IsBuiltIn();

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

        modelBuilder.Entity<IllustrationTag>()
            .Property(it => it.Source)
            .HasDefaultValue("manual");

        modelBuilder.Entity<IllustrationTag>()
            .Property(it => it.IsRejected)
            .HasDefaultValue(false);

        modelBuilder.Entity<IllustrationTag>()
            .Property(it => it.CreatedAt)
            .HasDefaultValueSql("now()");

        modelBuilder.Entity<IllustrationTag>()
            .HasIndex(it => new { it.IllustrationId, it.IsRejected });

        modelBuilder.Entity<IllustrationTag>()
            .HasIndex(it => new { it.TagId, it.IsRejected });

        modelBuilder.Entity<IllustrationTag>()
            .HasIndex(it => new { it.TagId, it.Source })
            .HasFilter("\"IsRejected\" = false")
            .HasDatabaseName("IX_IllustrationTags_TagId_Source_Active");

        modelBuilder.Entity<Tag>()
            .Property(t => t.DisplayNamesJson)
            .HasColumnType("jsonb");

        modelBuilder.Entity<Tag>()
            .HasIndex(t => t.NormalizedName)
            .IsUnique();

        modelBuilder.Entity<IllustrationFile>()
            .Property(f => f.RootName)
            .HasDefaultValue("local-default");

        modelBuilder.Entity<IllustrationFile>()
            .Property(f => f.HashAlgorithm)
            .HasDefaultValue("SHA256");

        modelBuilder.Entity<IllustrationFile>()
            .HasIndex(f => f.Checksum);

        modelBuilder.Entity<IllustrationFile>()
            .HasIndex(f => new { f.RootName, f.FilePath })
            .IsUnique();

        modelBuilder.Entity<IllustrationFile>()
            .HasIndex(f => new { f.IllustrationId, f.LastModified });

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

        modelBuilder.Entity<Illustration>()
            .HasIndex(i => new { i.IsDeleted, i.CreatedAt });

        modelBuilder.Entity<Illustration>()
            .HasIndex(i => new { i.IsDeleted, i.IsFavorite });

        modelBuilder.Entity<Illustration>()
            .HasIndex(i => i.Source);

        modelBuilder.Entity<Illustration>()
            .HasIndex(i => i.Rating);

        modelBuilder.Entity<Illustration>()
            .HasIndex(i => i.AutoTaggedAt);

        modelBuilder.Entity<IllustrationInferenceLog>()
            .HasOne(l => l.Illustration)
            .WithMany(i => i.InferenceLogs)
            .HasForeignKey(l => l.IllustrationId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<IllustrationInferenceLog>()
            .HasIndex(l => new { l.IllustrationId, l.Provider, l.ModelVersion })
            .IsUnique();

        modelBuilder.Entity<IllustrationExternalSource>()
            .HasOne(s => s.Illustration)
            .WithMany(i => i.ExternalSources)
            .HasForeignKey(s => s.IllustrationId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<IllustrationExternalSource>()
            .Property(s => s.RawMetadataJson)
            .HasColumnType("jsonb");

        modelBuilder.Entity<IllustrationExternalSource>()
            .HasIndex(s => new { s.IllustrationId, s.Platform })
            .IsUnique();

        modelBuilder.Entity<IllustrationExternalSource>()
            .HasIndex(s => new { s.Platform, s.ExternalId, s.PageIndex });

        modelBuilder.Entity<IllustrationExternalSource>()
            .HasIndex(s => s.PublishedAt);

        modelBuilder.Entity<IllustrationExternalSource>()
            .HasIndex(s => s.SyncStatus);

        modelBuilder.Entity<AuthorExternalAccount>()
            .HasOne(a => a.Author)
            .WithMany(au => au.ExternalAccounts)
            .HasForeignKey(a => a.AuthorId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<AuthorExternalAccount>()
            .HasIndex(a => new { a.Platform, a.ExternalUserId })
            .IsUnique();

        modelBuilder.Entity<BackgroundJob>()
            .Property(j => j.PayloadJson)
            .HasColumnType("jsonb");

        modelBuilder.Entity<BackgroundJob>()
            .Property(j => j.ResultSummaryJson)
            .HasColumnType("jsonb");

        modelBuilder.Entity<BackgroundJob>()
            .Property(j => j.ErrorSamplesJson)
            .HasColumnType("jsonb");

        modelBuilder.Entity<BackgroundJob>()
            .HasIndex(j => new { j.Status, j.QueuedAt });

        modelBuilder.Entity<BackgroundJob>()
            .HasIndex(j => new { j.JobType, j.QueuedAt });

        modelBuilder.Entity<AppSetting>()
            .HasKey(s => s.Key);

        modelBuilder.Entity<AppSetting>()
            .Property(s => s.Key)
            .HasMaxLength(128);

        modelBuilder.Entity<AppSetting>()
            .Property(s => s.ValueJson)
            .HasColumnType("jsonb");

        modelBuilder.Entity<IllustrationExternalSource>()
            .Property(s => s.LastError)
            .HasMaxLength(1000);

        modelBuilder.Entity<LibraryInitializationRun>()
            .Property(r => r.Status)
            .HasMaxLength(32);

        modelBuilder.Entity<LibraryInitializationRun>()
            .Property(r => r.TimeZoneId)
            .HasMaxLength(64);

        modelBuilder.Entity<LibraryInitializationRun>()
            .Property(r => r.PixivQuotaDate)
            .HasMaxLength(16);

        modelBuilder.Entity<LibraryInitializationRun>()
            .Property(r => r.AutoTagPausedReason)
            .HasMaxLength(500);

        modelBuilder.Entity<LibraryInitializationRun>()
            .Property(r => r.PixivPausedReason)
            .HasMaxLength(500);

        modelBuilder.Entity<LibraryInitializationRun>()
            .Property(r => r.PauseReason)
            .HasMaxLength(500);

        modelBuilder.Entity<LibraryInitializationRun>()
            .Property(r => r.TargetRootsJson)
            .HasColumnType("jsonb");

        modelBuilder.Entity<LibraryInitializationRun>()
            .HasIndex(r => new { r.Status, r.CreatedAt });

        modelBuilder.Entity<ManagedStorageRoot>()
            .Property(r => r.Name)
            .HasMaxLength(64);

        modelBuilder.Entity<ManagedStorageRoot>()
            .Property(r => r.DisplayName)
            .HasMaxLength(128);

        modelBuilder.Entity<ManagedStorageRoot>()
            .Property(r => r.RootDirectory)
            .HasMaxLength(1024);

        modelBuilder.Entity<ManagedStorageRoot>()
            .Property(r => r.SentinelFile)
            .HasMaxLength(128);

        modelBuilder.Entity<ManagedStorageRoot>()
            .HasIndex(r => r.Name)
            .IsUnique();

        modelBuilder.Entity<ManagedStorageRoot>()
            .HasIndex(r => r.CreatedAt);

        modelBuilder.Entity<DuplicateGroupSnapshot>()
            .HasKey(d => d.Checksum);

        modelBuilder.Entity<DuplicateGroupSnapshot>()
            .Property(d => d.Checksum)
            .HasMaxLength(128);

        modelBuilder.Entity<DuplicateGroupSnapshot>()
            .HasIndex(d => new { d.FileCount, d.TotalSizeBytes });

        modelBuilder.Entity<DuplicateGroupSnapshot>()
            .HasIndex(d => new { d.ReclaimableBytes, d.FileCount });

        modelBuilder.Entity<LibraryInitializationItem>()
            .Property(i => i.Track)
            .HasMaxLength(16);

        modelBuilder.Entity<LibraryInitializationItem>()
            .Property(i => i.Status)
            .HasMaxLength(16);

        modelBuilder.Entity<LibraryInitializationItem>()
            .Property(i => i.ExternalId)
            .HasMaxLength(64);

        modelBuilder.Entity<LibraryInitializationItem>()
            .Property(i => i.FileLabel)
            .HasMaxLength(512);

        modelBuilder.Entity<LibraryInitializationItem>()
            .Property(i => i.ErrorMessage)
            .HasMaxLength(1000);

        modelBuilder.Entity<LibraryInitializationItem>()
            .HasOne(i => i.Run)
            .WithMany(r => r.Items)
            .HasForeignKey(i => i.RunId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<LibraryInitializationItem>()
            .HasOne(i => i.Illustration)
            .WithMany()
            .HasForeignKey(i => i.IllustrationId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<LibraryInitializationItem>()
            .HasIndex(i => new { i.RunId, i.Track, i.IllustrationId })
            .IsUnique();

        modelBuilder.Entity<LibraryInitializationItem>()
            .HasIndex(i => new { i.RunId, i.Track, i.Status, i.CreatedAt });

        modelBuilder.Entity<LibraryInitializationItem>()
            .HasIndex(i => new { i.RunId, i.Track, i.Status, i.ExternalId });

        modelBuilder.Entity<LibraryInitializationItem>()
            .HasIndex(i => new { i.IllustrationId, i.Track, i.Status });
    }
}
