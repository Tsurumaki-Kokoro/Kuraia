namespace Kuraia.Backend.Services.Tags;

public readonly record struct TagUsageCounts(int Total, int Ai, int Pixiv, int Manual);

public interface ITagUsageCache
{
    Task<IReadOnlyDictionary<Guid, TagUsageCounts>> GetCountsAsync(CancellationToken cancellationToken = default);
    void Invalidate();
}
