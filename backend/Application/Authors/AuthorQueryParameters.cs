namespace Kuraia.Backend.Application.Authors;

public class AuthorQueryParameters
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string? Search { get; set; }
    public string? SortBy { get; set; } = "name";
    public string? SortDirection { get; set; } = "asc";
    public List<Guid>? Ids { get; set; }
}
