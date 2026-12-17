using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public static class HostComposition
{
    public static void Configure(IServiceCollection services, IConfiguration configuration) =>
        HttpHostModules.Configure(services, configuration, () => RegisterServer(services, configuration));

    private static void RegisterServer(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddShared(provider => ServerConfigurationOptions.Read(configuration.GetSection("Server"),
            provider.GetServices<IServerOptionsContributor>()));
        services.TryAddEnumerable(SharedServices.Describe<IGameInputFormatReader, JsonGameInputReader>());
        services.TryAddShared<IGameInputFacade, GameInputFacade>();

        services.TryAddShared(TimeProvider.System);
        GameRuleComposition.RegisterServices(services, configuration);
        ServerHostComposition.Configure(services);
    }
}
