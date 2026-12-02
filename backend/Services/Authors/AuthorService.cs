using Kuraia.Backend.Application.Authors;
using Kuraia.Backend.Application.Illustrations;
using Kuraia.Backend.Domain;
using Kuraia.Backend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kuraia.Backend.Services.Authors;

public class AuthorService : IAuthorService
{
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 100;

    private readonly AppDbContext _dbContext;

    public AuthorService(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PagedResult<AuthorListItemDto>> GetAuthorsAsync(
        AuthorQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        var hasIds = query.Ids is { Count: > 0 };
        var page = query.Page <= 0 ? 1 : query.Page;
        var pageSize = hasIds
            ? Math.Min(Math.Max(query.PageSize <= 0 ? DefaultPageSize : query.PageSize, query.Ids!.Count), 500)
            : (query.PageSize <= 0 ? DefaultPageSize : Math.Min(query.PageSize, MaxPageSize));

        var authors = _dbContext.Authors.AsQueryable();

        if (hasIds)
        {
            var idSet = query.Ids!;
            authors = authors.Where(a => idSet.Contains(a.Id));
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim().ToLower();
            authors = authors.Where(a => a.Name.ToLower().Contains(search));
        }

        var sortDirection = (query.SortDirection ?? "asc").ToLowerInvariant();
        authors = (query.SortBy ?? "name").ToLowerInvariant() switch
        {
            "createdat" => sortDirection == "asc"
                ? authors.OrderBy(a => a.CreatedAt)
                : authors.OrderByDescending(a => a.CreatedAt),
            "illustrationcount" => sortDirection == "asc"
                ? authors.OrderBy(a => a.IllustrationAuthors.Count(ia => !ia.Illustration.IsDeleted))
                : authors.OrderByDescending(a => a.IllustrationAuthors.Count(ia => !ia.Illustration.IsDeleted)),
            _ => sortDirection == "asc"
                ? authors.OrderBy(a => a.Name)
                : authors.OrderByDescending(a => a.Name)
        };

        var totalItems = await authors.LongCountAsync(cancellationToken);
        var totalPages = totalItems == 0
            ? 0
            : (int)Math.Ceiling(totalItems / (double)pageSize);

        var skip = (page - 1) * pageSize;

        var items = await authors
            .Skip(skip)
            .Take(pageSize)
            .Select(a => new AuthorListItemDto
            {
                Id = a.Id,
                Name = a.Name,
                Description = a.Description,
                AvatarPath = a.AvatarPath,
                CreatedAt = a.CreatedAt,
                UpdatedAt = a.UpdatedAt,
                IllustrationCount = a.IllustrationAuthors.Count(ia => !ia.Illustration.IsDeleted),
                ExternalAccounts = a.ExternalAccounts
                    .Select(ea => new AuthorExternalAccountDto
                    {
                        Platform = ea.Platform,
                        ExternalUserId = ea.ExternalUserId,
                        ExternalAccount = ea.ExternalAccount,
                        DisplayName = ea.DisplayName,
                        ProfileUrl = ea.ProfileUrl,
                        SyncedAt = ea.SyncedAt
                    })
                    .ToList()
            })
            .ToListAsync(cancellationToken);

        return new PagedResult<AuthorListItemDto>
        {
            Page = page,
            PageSize = pageSize,
            TotalItems = totalItems,
            TotalPages = totalPages,
            Items = items
        };
    }

    public async Task<AuthorDetailDto?> GetAuthorByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Authors
            .Where(a => a.Id == id)
            .Select(a => new AuthorDetailDto
            {
                Id = a.Id,
                Name = a.Name,
                Description = a.Description,
                AvatarPath = a.AvatarPath,
                CreatedAt = a.CreatedAt,
                UpdatedAt = a.UpdatedAt,
                IllustrationCount = a.IllustrationAuthors.Count(ia => !ia.Illustration.IsDeleted),
                ExternalAccounts = a.ExternalAccounts
                    .Select(ea => new AuthorExternalAccountDto
                    {
                        Platform = ea.Platform,
                        ExternalUserId = ea.ExternalUserId,
                        ExternalAccount = ea.ExternalAccount,
                        DisplayName = ea.DisplayName,
                        ProfileUrl = ea.ProfileUrl,
                        SyncedAt = ea.SyncedAt
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<AuthorDetailDto> CreateAuthorAsync(CreateAuthorRequest request, CancellationToken cancellationToken = default)
    {
        var existing = await _dbContext.Authors
            .AnyAsync(a => a.Name == request.Name, cancellationToken);

        if (existing)
        {
            throw new InvalidOperationException($"Author with name '{request.Name}' already exists.");
        }

        var author = new Author
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            Description = request.Description,
            AvatarPath = request.AvatarPath,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };

        _dbContext.Authors.Add(author);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new AuthorDetailDto
        {
            Id = author.Id,
            Name = author.Name,
            Description = author.Description,
            AvatarPath = author.AvatarPath,
            CreatedAt = author.CreatedAt,
            UpdatedAt = author.UpdatedAt,
            IllustrationCount = 0
        };
    }

    public async Task<AuthorDetailDto?> UpdateAuthorAsync(Guid id, UpdateAuthorRequest request, CancellationToken cancellationToken = default)
    {
        var author = await _dbContext.Authors.FindAsync(new object[] { id }, cancellationToken);
        if (author == null) return null;

        if (request.Name.HasValue && request.Name.Value != null && request.Name.Value != author.Name)
        {
            var nameExists = await _dbContext.Authors
                .AnyAsync(a => a.Name == request.Name.Value && a.Id != id, cancellationToken);
            if (nameExists)
            {
                throw new InvalidOperationException($"Author with name '{request.Name.Value}' already exists.");
            }
            author.Name = request.Name.Value;
        }

        if (request.Description.HasValue)
            author.Description = request.Description.Value;

        if (request.AvatarPath.HasValue)
            author.AvatarPath = request.AvatarPath.Value;

        author.UpdatedAt = DateTimeOffset.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        return await GetAuthorByIdAsync(id, cancellationToken);
    }

    public async Task<bool> DeleteAuthorAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var author = await _dbContext.Authors.FindAsync(new object[] { id }, cancellationToken);
        if (author == null) return false;

        _dbContext.Authors.Remove(author);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }
}
