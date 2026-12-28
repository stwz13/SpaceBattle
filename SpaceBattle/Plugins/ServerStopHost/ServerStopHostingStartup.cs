using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public sealed class ServerStopHostingStartup : IHttpHostModule
{
    public void Configure(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddShared(provider => new ServerStopLifecycle(
            () => provider.GetRequiredService<IBattleApplication>().Runtime.Server));
        services.AddHostedService(provider => provider.GetRequiredService<ServerStopLifecycle>());
        services.TryAddShared(provider => new BattleShutdown(provider.GetRequiredService<IHostApplicationLifetime>().StopApplication));
        services.TryAddShared<ServerStopAccess>();
        services.TryAddEnumerable(SharedServices.Describe<IHttpRouteModule, ServerStopEndpoints>());
    }
}
