using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

[assembly: HostingStartup(typeof(SpaceBattle.Http.OperatorTransferHostingStartup))]

namespace SpaceBattle.Http;

public sealed class OperatorTransferHostingStartup : IHostingStartup
{
    public void Configure(IWebHostBuilder builder) => builder.ConfigureServices(services =>
    {
        services.TryAddShared<IOperatorTransferAccess, OperatorTransferAccess>();
        services.TryAddShared<ITransferTargetCatalog>(provider =>
        {
            var addresses = provider.GetRequiredService<PeerTransferOptions>().Peers;
            return new ConfiguredTransferTargetCatalog(provider.GetRequiredService<IReadOnlyDictionary<string, IRemoteServer>>(),
                name => addresses.TryGetValue(name, out var address) ? new Uri(address).IsLoopback : null);
        });
        services.TryAddEnumerable(SharedServices.Describe<IHttpRouteModule, OperatorTransferEndpoints>());
    });
}
