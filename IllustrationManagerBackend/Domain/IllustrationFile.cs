namespace IllustrationManagerBackend.Domain;

public class IllustrationFile
{
    public Guid Id { get; set; }
    public Guid IllustrationId { get; set; }
    public Illustration Illustration { get; set; } = null!;

    public string RootName { get; set; } = "local-default";
    public string FilePath { get; set; } = null!;
    public string FileName { get; set; } = null!;
    public string FileExtension { get; set; } = null!;
    public long FileSizeBytes { get; set; }

    public string Checksum { get; set; } = null!;
    public string HashAlgorithm { get; set; } = null!;

    public int Width { get; set; }
    public int Height { get; set; }
    public double? AspectRatio { get; set; }
    public string? ColorSpace { get; set; }

    public string? ThumbnailPath { get; set; }

    // 使用文件本身的修改时间作为统一的时间戳
    public DateTimeOffset LastModified { get; set; }

    public bool IsMissing { get; set; }
}
