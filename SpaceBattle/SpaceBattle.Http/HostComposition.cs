using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public static class HostComposition
{
    public static void Configure(IServiceCollection services, IConfiguration configuration)
    {
        var lifecycleModules = HttpHostModules.Configure(services, configuration);
        services.TryAddShared(_ => ServerConfigurationOptions.Read(configuration.GetSection("Server")));
        services.TryAddEnumerable(SharedServices.Describe<IGameInputFormatReader, JsonGameInputReader>());
        services.TryAddShared<IGameInputFacade, GameInputFacade>();

        services.TryAddShared(TimeProvider.System);
        GameRuleComposition.RegisterServices(services, configuration);
        ServerHostComposition.Configure(services);
        foreach (var module in lifecycleModules) module.RegisterAfterServer(services);
    }
}
