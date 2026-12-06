using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

[assembly: HostingStartup(typeof(SpaceBattle.Http.ServerStopHostingStartup))]

namespace SpaceBattle.Http;

public sealed class ServerStopHostingStartup : IHostingStartup
{
    public void Configure(IWebHostBuilder builder) => builder.ConfigureServices(services =>
    {
        services.TryAddShared(provider => new ServerStopLifecycle(
            () => provider.GetRequiredService<IServerApplication>().Runtime.Server));
        services.AddHostedService(provider => provider.GetRequiredService<ServerStopLifecycle>());
        services.TryAddShared<ServerStopAccess>();
        services.TryAddEnumerable(SharedServices.Describe<IHttpRouteModule, ServerStopEndpoints>());
    });
}
