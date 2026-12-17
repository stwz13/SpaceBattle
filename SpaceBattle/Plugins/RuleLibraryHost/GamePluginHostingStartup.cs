using SpaceBattle.Modules;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public sealed class GamePluginHostingStartup : IHttpHostModule
{
    public void Configure(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddShared(configuration);
        services.TryAddShared<PublishedPluginFiles>();
        services.TryAddShared<IGamePackageReader, GamePackageReader>();
        services.TryAddShared<GamePluginLoader>();
        services.TryAddShared<IGamePluginCatalog>(provider => provider.GetRequiredService<GamePluginLoader>());
        services.TryAddEnumerable(SharedServices.Describe<IHttpRouteModule, RuleLibraryEndpoints>());
        services.TryAddShared(provider => new GamePluginActivation(
            provider.GetRequiredService<IServerApplication>().Runtime, provider.GetRequiredService<IGamePluginCatalog>().Load));
        services.TryAddEnumerable(SharedServices.Describe<IServerExtension, SnapshotExtension>());
        services.TryAddEnumerable(SharedServices.Describe<IHttpRouteModule, GamePluginEndpoints>());
    }

    private sealed class SnapshotExtension(IGamePluginCatalog catalog, GameRuleLibrary library) : IServerExtension
    {
        public void Configure(ServerExtensionRegistration registration) => registration.AfterCommands(_ =>
            RegisterIoCDependencyGamePlugins.RegisterRestore(catalog.Load, library.Prepare));
    }
}
