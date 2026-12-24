using Adapters.Execution;

public sealed class JournalStores(IJournalStoreFactory[] factories)
{
    private readonly Dictionary<string, IJournalStoreFactory> _providers = factories
        .SelectMany(factory => factory.Schemes.Select(scheme => (scheme, factory)))
        .ToDictionary(pair => pair.scheme, pair => pair.factory, StringComparer.OrdinalIgnoreCase);

    public IJournalStore Open(string location)
    {
        var scheme = Uri.TryCreate(location, UriKind.Absolute, out var uri) ? uri.Scheme : Uri.UriSchemeFile;
        if (!_providers.TryGetValue(scheme, out var factory))
            throw new ArgumentException("Unsupported journal scheme. Registry requires HTTPS.");
        return factory.Open(location);
    }
}
