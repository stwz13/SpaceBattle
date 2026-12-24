using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public sealed class PeerTransferHostModule : IHttpServerLifecycleModule
{
    public void Configure(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddShared<ITransferTransportPolicy, SecureTransferTransport>();
        services.AddOptions<PeerTransferOptions>().Bind(configuration.GetSection("ServerTransfer"))
            .Validate(options => options.SharedKey.Length == 0 ? options.Peers.Count == 0
                : options.SharedKey.Length >= 32 && options.SharedKey.All(c => char.IsAsciiLetterOrDigit(c) || "-._~+/=".Contains(c)),
                "ServerTransfer:SharedKey must contain at least 32 bearer-token characters when enabled.")
            .Validate<ITransferTransportPolicy>((options, policy) => options.Peers.Values.All(value => PeerTransferOptions.IsPeerAddress(value, policy)),
                "Invalid transfer origin or transport denied.")
            .Validate(options => options.RequestTimeout > TimeSpan.Zero && options.RetryDelay > TimeSpan.Zero
                && options.PreparedLifetime > options.RequestTimeout, "Invalid server transfer timeouts.")
            .ValidateOnStart();
        services.TryAddShared(provider => provider.GetRequiredService<IOptions<PeerTransferOptions>>().Value);
        services.TryAddEnumerable(SharedServices.Describe<IHttpRouteModule, PeerTransferEndpoints>());
        services.TryAddEnumerable(SharedServices.Describe<IHttpRouteModule, PlayerTransferEndpoints>());
        services.TryAddShared<IPeerTransferKey, PeerTransferKey>();
        services.TryAddShared<ITransferRouteStore, FileTransferRouteStore>();
        services.TryAddEnumerable(SharedServices.Describe<IServerExtension, TransferAdmissionExtension>());
        services.TryAddShared<GameTransferRoutes>();
        services.TryAddShared<IGameLocation>(provider => provider.GetRequiredService<GameTransferRoutes>());
        services.TryAddEnumerable(SharedServices.Describe<ITransferRouteMatcher, BattleTransferRoutes>());
        services.TryAddEnumerable(SharedServices.Describe<IHttpRouteModule, TransferredGameProxy>());
        services.TryAddShared(provider =>
        {
            var application = provider.GetRequiredService<IServerApplication>();
            var routes = provider.GetRequiredService<GameTransferRoutes>();
            var peers = provider.GetRequiredService<IReadOnlyDictionary<string, IRemoteServer>>();
            return new HttpGameServices(application.Tokens, application.Receiver,
                (id, destination) => routes.Transfer(application, peers, id, destination));
        });
        services.TryAddShared(provider => new IncomingTransfers(
            () => provider.GetRequiredService<IServerApplication>().Runtime,
            provider.GetRequiredService<PeerTransferOptions>(), provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<ILogger<IncomingTransfers>>(), provider.GetRequiredService<IGameInputFacade>()));
        services.TryAddShared<IIncomingTransfers>(provider => provider.GetRequiredService<IncomingTransfers>());
        services.TryAddShared<ITransferExpiry>(provider => provider.GetRequiredService<IncomingTransfers>());
        services.AddHttpClient(PeerTransferConnection.ClientName, (provider, client) =>
            client.Timeout = provider.GetRequiredService<PeerTransferOptions>().RequestTimeout)
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false,
            });
        services.TryAddShared<IReadOnlyDictionary<string, IRemoteServer>>(provider =>
        {
            var options = provider.GetRequiredService<PeerTransferOptions>();
            var clients = provider.GetRequiredService<IHttpClientFactory>();
            return options.Peers.ToDictionary(peer => peer.Key, peer => (IRemoteServer)new HttpRemoteServer(
                new PeerTransferConnection(clients, new Uri(peer.Value), options.SharedKey),
                options.RetryDelay), StringComparer.Ordinal);
        });
    }

    public void RegisterAfterServer(IServiceCollection services) =>
        services.AddHostedService<TransferExpiryService>();
}
