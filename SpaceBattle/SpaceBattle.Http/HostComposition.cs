using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public static class HostComposition
{
    public static void Configure(IServiceCollection services, IConfiguration configuration) =>
        Configure(services, configuration, ServerHostComposition.Configure);

    internal static void Configure(IServiceCollection services, IConfiguration configuration,
        Action<IServiceCollection> attach) =>
        HttpHostModules.Configure(services, configuration, () =>
        {
            RegisterServer(services, configuration);
            attach(services);
        });

    private static void RegisterServer(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddShared(provider => ServerConfigurationOptions.Read(configuration.GetSection("Server"),
            provider.GetServices<IBattleOptionsContributor>()));
        services.TryAddEnumerable(SharedServices.Describe<IGameInputFormatReader, JsonGameInputReader>());
        services.TryAddShared<IGameInputFacade, GameInputFacade>();

        services.TryAddShared(TimeProvider.System);
        GameRuleComposition.RegisterServices(services, configuration);
        services.TryAddShared<IReadOnlyDictionary<string, IRemoteServer>>(_ => new Dictionary<string, IRemoteServer>());
    }
}
