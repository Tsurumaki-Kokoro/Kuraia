namespace Kuraia.Backend.Application.Illustrations;

public class UpdateIllustrationRequest
{
    public string? Title { get; set; }
    public string? Description { get; set; }
    public bool? IsFavorite { get; set; }
}

public class AddTagRequest
{
    public Guid TagId { get; set; }
}

public class AddAuthorRequest
{
    public Guid AuthorId { get; set; }
}

public class BulkIllustrationRequest
{
    public List<Guid> IllustrationIds { get; set; } = new();
    public string Action { get; set; } = null!;
    public List<Guid>? TagIds { get; set; }
    public List<Guid>? AuthorIds { get; set; }
}

public class BulkIllustrationResult
{
    public int Requested { get; set; }
    public int Affected { get; set; }
    public int NotFound { get; set; }
}

public class HardDeleteIllustrationSummaryDto
{
    public int DeletedIllustrations { get; set; }
    public int SkippedActive { get; set; }
    public int NotFound { get; set; }
    public int DeletedThumbnails { get; set; }
    public int PhysicalFilesDeleted { get; set; }
    public int PhysicalFilesSkippedReadOnly { get; set; }
    public int PhysicalFilesFailed { get; set; }
}

public class BulkHardDeleteRequest
{
    public List<Guid> IllustrationIds { get; set; } = new();
    public bool DeletePhysicalFiles { get; set; }
}
