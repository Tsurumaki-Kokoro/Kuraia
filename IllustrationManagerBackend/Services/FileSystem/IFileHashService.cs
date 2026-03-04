namespace IllustrationManagerBackend.Services.FileSystem;

public interface IFileHashService
{
    Task<string> ComputeChecksumAsync(string fullPath, CancellationToken cancellationToken = default);
}

public class Sha256FileHashService : IFileHashService
{
    public async Task<string> ComputeChecksumAsync(string fullPath, CancellationToken cancellationToken = default)
    {
        await using var stream = File.OpenRead(fullPath);
        using var sha = System.Security.Cryptography.SHA256.Create();
        var hash = await sha.ComputeHashAsync(stream, cancellationToken);
        return Convert.ToHexString(hash);
    }
}

