namespace IllustrationManagerBackend.Domain;

public class IllustrationFile
{
    public Guid Id { get; set; }
    public Guid IllustrationId { get; set; }
    public Illustration Illustration { get; set; } = null!;

    public string FilePath { get; set; } = null!;
    public string FileName { get; set; } = null!;
    public string FileExtension { get; set; } = null!;
    public long FileSizeBytes { get; set; }

    public string Checksum { get; set; } = null!;
    public string HashAlgorithm { get; set; } = "SHA256";

    public int Width { get; set; }
    public int Height { get; set; }
    public double? AspectRatio { get; set; }
    public string? ColorSpace { get; set; }

    public string? ThumbnailPath { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset LastScannedAt { get; set; }
    public bool IsMissing { get; set; }
}

