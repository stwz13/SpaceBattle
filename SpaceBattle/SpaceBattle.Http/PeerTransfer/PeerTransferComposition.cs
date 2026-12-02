using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class PeerTransferOptions
{
    public string SharedKey { get; set; } = string.Empty;
    public Dictionary<string, string> Peers { get; set; } = new(StringComparer.Ordinal);
    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(10);
    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromSeconds(1);
    public TimeSpan PreparedLifetime { get; set; } = TimeSpan.FromSeconds(60);

    public static bool IsPeerAddress(string value) => Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback))
        && string.IsNullOrEmpty(uri.UserInfo) && uri.AbsolutePath == "/"
        && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment);
}

internal interface IPeerTransferKey
{
    bool Accepts(string authorization);
}

internal sealed class PeerTransferKey(PeerTransferOptions options) : IPeerTransferKey
{
    private readonly byte[] _expected = Digest(options.SharedKey);

    public bool Accepts(string authorization)
    {
        const string bearer = "Bearer ";
        return options.SharedKey.Length > 0 && authorization.StartsWith(bearer, StringComparison.OrdinalIgnoreCase)
            && CryptographicOperations.FixedTimeEquals(_expected, Digest(authorization[bearer.Length..]));
    }

    private static byte[] Digest(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));
}

internal static class PeerTransferComposition
{
    public static void Configure(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<PeerTransferOptions>().Bind(configuration.GetSection("ServerTransfer"))
            .Validate(options => options.SharedKey.Length == 0 ? options.Peers.Count == 0
                : options.SharedKey.Length >= 32 && options.SharedKey.All(c => char.IsAsciiLetterOrDigit(c) || "-._~+/=".Contains(c)),
                "ServerTransfer:SharedKey must contain at least 32 bearer-token characters when enabled.")
            .Validate(options => options.Peers.Values.All(PeerTransferOptions.IsPeerAddress),
                "Transfer peers require an HTTPS origin or a loopback HTTP origin.")
            .Validate(options => options.RequestTimeout > TimeSpan.Zero && options.RetryDelay > TimeSpan.Zero
                && options.PreparedLifetime > options.RequestTimeout, "Invalid server transfer timeouts.")
            .ValidateOnStart();
        services.TryAddSingleton(provider => provider.GetRequiredService<IOptions<PeerTransferOptions>>().Value);
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IPeerTransferKey, PeerTransferKey>();
        services.TryAddSingleton(provider => new IncomingTransfers(
            () => provider.GetRequiredService<IServerApplication>().Runtime,
            provider.GetRequiredService<PeerTransferOptions>(), provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<ILogger<IncomingTransfers>>(), provider.GetRequiredService<IGameInputFacade>()));
        services.TryAddSingleton<IIncomingTransfers>(provider => provider.GetRequiredService<IncomingTransfers>());
        services.TryAddSingleton<ITransferExpiry>(provider => provider.GetRequiredService<IncomingTransfers>());
        services.AddHttpClient(PeerTransferConnection.ClientName, (provider, client) =>
            client.Timeout = provider.GetRequiredService<PeerTransferOptions>().RequestTimeout)
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false,
            });
        services.TryAddSingleton<IReadOnlyDictionary<string, IRemoteServer>>(provider =>
        {
            var options = provider.GetRequiredService<PeerTransferOptions>();
            var clients = provider.GetRequiredService<IHttpClientFactory>();
            return options.Peers.ToDictionary(peer => peer.Key, peer => (IRemoteServer)new HttpRemoteServer(
                new PeerTransferConnection(clients, new Uri(peer.Value), options.SharedKey),
                options.RetryDelay), StringComparer.Ordinal);
        });
    }

    public static void AddExpiryService(IServiceCollection services) =>
        services.AddHostedService<TransferExpiryService>();
}
