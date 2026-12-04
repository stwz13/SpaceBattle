using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public static class HostComposition
{
    public static void Configure(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddShared(_ => ServerConfigurationOptions.Read(configuration.GetSection("Server")));
        services.TryAddEnumerable(SharedServices.Describe<IGameInputFormatReader, JsonGameInputReader>());
        services.TryAddShared<IGameInputFacade, GameInputFacade>();

        PeerTransferComposition.Configure(services, configuration);
        PlayerTokenComposition.Configure(services, configuration);
        PlayerProgramComposition.Configure(services, configuration);
        BattleHostComposition.Configure(services, configuration);
        GameRuleComposition.RegisterServices(services, configuration);
        ServerHostComposition.Configure(services, configuration);
        PeerTransferComposition.AddExpiryService(services);
    }
}
