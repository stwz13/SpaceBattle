using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.AspNetCore.Hosting;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public sealed class OperatorTransferHostingStartup : IHostingStartup, IHttpHostModule
{
    public void Configure(IWebHostBuilder builder) => builder.ConfigureServices((context, services) =>
        Configure(services, context.Configuration));

    public void Configure(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddShared<IOperatorTransferAccess, OperatorTransferAccess>();
        services.TryAddShared<ITransferTargetCatalog>(provider =>
        {
            var addresses = provider.GetRequiredService<PeerTransferOptions>().Peers;
            return new ConfiguredTransferTargetCatalog(provider.GetRequiredService<IReadOnlyDictionary<string, IRemoteServer>>(),
                name => addresses.TryGetValue(name, out var address) ? new Uri(address).IsLoopback : null);
        });
        services.TryAddEnumerable(SharedServices.Describe<IHttpRouteModule, OperatorTransferEndpoints>());
    }
}
