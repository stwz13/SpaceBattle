using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

[assembly: HostingStartup(typeof(SpaceBattle.Http.GamePluginHostingStartup))]

namespace SpaceBattle.Http;

public sealed class GamePluginHostingStartup : IHostingStartup
{
    public void Configure(IWebHostBuilder builder) => builder.ConfigureServices(services =>
    {
        services.TryAddSingleton<GamePluginLoader>();
        services.TryAddSingleton(provider => new GamePluginActivation(
            provider.GetRequiredService<IServerApplication>().Runtime, provider.GetRequiredService<GamePluginLoader>().Load));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IServerExtension, SnapshotExtension>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHttpRouteModule, GamePluginEndpoints>());
    });

    private sealed class SnapshotExtension(GamePluginLoader loader) : IServerExtension
    {
        public void Configure(ServerExtensionRegistration registration) => registration.AfterCommands(_ =>
            RegisterIoCDependencyGamePlugins.RegisterRestore(loader.Load));
    }
}
