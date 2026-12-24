using Adapters.Execution;

public sealed class RegistryStoreFactory : IJournalStoreFactory, IDisposable
{
    private readonly List<HttpClient> _clients = [];
    public IEnumerable<string> Schemes => [Uri.UriSchemeHttps, Uri.UriSchemeHttp];

    public IJournalStore Open(string location)
    {
        var url = new Uri(location, UriKind.Absolute);
        if (url.Scheme != Uri.UriSchemeHttps && !(url.IsLoopback && url.Scheme == Uri.UriSchemeHttp))
            throw new ArgumentException("Registry requires HTTPS.");
        var token = Environment.GetEnvironmentVariable("REGISTRY_TOKEN") ?? throw new InvalidOperationException("Missing node credential.");
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
            { Timeout = TimeSpan.FromSeconds(5), BaseAddress = url };
        _clients.Add(client);
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        return new RemoteStore(client);
    }

    public void Dispose()
    {
        foreach (var client in _clients) client.Dispose();
    }
}
