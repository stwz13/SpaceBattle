using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

[assembly: HostingStartup(typeof(SpaceBattle.Http.GamePluginHostingStartup))]

namespace SpaceBattle.Http;

public sealed class GamePluginHostingStartup : IHostingStartup
{
    public void Configure(IWebHostBuilder builder) => builder.ConfigureServices(services =>
    {
        services.TryAddShared<PublishedPluginFiles>();
        services.TryAddShared(provider => new LiveRuleChanges(provider.GetRequiredService<IServerApplication>().Runtime,
            provider.GetRequiredService<GameRuleLibrary>().Prepare, provider.GetRequiredService<IGameRuleValidation>(),
            RegisterIoCDependencyGamePlugins.ReadConfiguration, RegisterIoCDependencyGamePlugins.Apply));
        services.TryAddEnumerable(SharedServices.Describe<IHttpRouteModule, LiveRuleEndpoints>());
        services.TryAddShared<GamePluginLoader>();
        services.TryAddShared<IGamePluginCatalog>(provider => provider.GetRequiredService<GamePluginLoader>());
        services.TryAddEnumerable(SharedServices.Describe<IHttpRouteModule, RuleLibraryEndpoints>());
        services.TryAddShared(provider => new GamePluginActivation(
            provider.GetRequiredService<IServerApplication>().Runtime, provider.GetRequiredService<IGamePluginCatalog>().Load));
        services.TryAddEnumerable(SharedServices.Describe<IServerExtension, SnapshotExtension>());
        services.TryAddEnumerable(SharedServices.Describe<IHttpRouteModule, GamePluginEndpoints>());
    });

    private sealed class SnapshotExtension(IGamePluginCatalog catalog, GameRuleLibrary library) : IServerExtension
    {
        public void Configure(ServerExtensionRegistration registration) => registration.AfterCommands(_ =>
            RegisterIoCDependencyGamePlugins.RegisterRestore(catalog.Load, library.Prepare));
    }
}
