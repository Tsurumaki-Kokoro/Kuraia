using IllustrationManagerBackend.Configuration;
using Microsoft.Extensions.Options;

namespace IllustrationManagerBackend.Services.Tagging;

public sealed class AutoTaggerProviderResolver : IAutoTaggerProviderResolver
{
    private readonly IReadOnlyList<IAutoTaggerProvider> _providers;
    private readonly AutoTaggingOptions _options;

    public AutoTaggerProviderResolver(
        IEnumerable<IAutoTaggerProvider> providers,
        IOptions<AutoTaggingOptions> options)
    {
        _providers = providers.ToList();
        _options = options.Value;
    }

    public IAutoTaggerProvider Resolve(string? providerName = null)
    {
        var targetName = string.IsNullOrWhiteSpace(providerName)
            ? _options.DefaultProvider
            : providerName.Trim();

        var matched = _providers.FirstOrDefault(p =>
            string.Equals(p.ProviderName, targetName, StringComparison.OrdinalIgnoreCase));

        if (matched != null)
        {
            return matched;
        }

        if (_providers.Count > 0 && string.IsNullOrWhiteSpace(providerName))
        {
            return _providers[0];
        }

        throw new InvalidOperationException($"Auto-tagger provider '{targetName}' is not registered.");
    }

    public IReadOnlyList<AutoTaggerProviderStatus> GetAllStatuses()
    {
        return _providers.Select(p => p.GetStatus()).ToList();
    }
}
