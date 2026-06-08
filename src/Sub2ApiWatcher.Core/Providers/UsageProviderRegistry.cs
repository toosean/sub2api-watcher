namespace Sub2ApiWatcher.Core.Providers;

public sealed class UsageProviderRegistry
{
    private readonly IReadOnlyDictionary<string, IUsageProvider> _providers;

    public UsageProviderRegistry(IEnumerable<IUsageProvider> providers)
    {
        _providers = providers.ToDictionary(provider => provider.Id, StringComparer.OrdinalIgnoreCase);
    }

    public IUsageProvider GetRequired(string providerId)
    {
        if (_providers.TryGetValue(providerId, out var provider))
        {
            return provider;
        }

        throw new InvalidOperationException($"Usage provider '{providerId}' is not registered.");
    }
}
