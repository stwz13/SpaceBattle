using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public static class HostComposition
{
    public static void Configure(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHttpRouteModule, WebClientRoutes>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHttpRouteModule, PlayerPluginEndpoints>());
        services.TryAddSingleton(_ => configuration.GetSection("Dashboard").Get<DashboardOptions>() ?? new DashboardOptions());
        services.TryAddSingleton<DashboardMetrics>();
        services.TryAddSingleton<DashboardLoadLab>();
        services.AddHostedService(provider => provider.GetRequiredService<DashboardLoadLab>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IServerExtension, DashboardRuntimeExtension>());
        services.AddHostedService<DashboardSampler>();

        services.TryAddSingleton(_ => ServerConfigurationOptions.Read(configuration.GetSection("Server")));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IGameInputFormatReader, JsonGameInputReader>());
        services.TryAddSingleton<IGameInputFacade, GameInputFacade>();
        services.TryAddSingleton<IReadOnlyDictionary<string, ICommandPlugin>>(provider => CommandPluginLoader.Load(
            configuration.GetSection("Server:CommandPlugins").Get<string[]>() ?? [], provider.GetRequiredService<ServerOptions>()));

        PeerTransferComposition.Configure(services, configuration);
        PlayerTokenComposition.Configure(services, configuration);
        PlayerProgramComposition.Configure(services, configuration);
        BattleHostComposition.Configure(services, configuration);
        GameRuleComposition.RegisterServices(services, configuration);
        ServerHostComposition.Configure(services);
        PeerTransferComposition.AddExpiryService(services);
    }
}
