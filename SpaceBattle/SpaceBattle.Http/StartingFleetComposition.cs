using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal static class StartingFleetComposition
{
    public static void Configure(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(provider => StartingFleetCatalog.Load(
            configuration["GameRules:FleetCatalog"] ?? StartingFleetCatalog.DefaultPath,
            provider.GetRequiredService<BattleParticipantKinds>().Names,
            provider.GetRequiredService<IGameInputFacade>(), provider.GetServices<IStartingFleetValueType>()));
        services.TryAddSingleton<IStartingFleetPlanner, StartingFleetPlanner>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IGameRuleParameter, StartingFleetParameter>(provider =>
            StartingFleetParameter.FromPlanner(provider.GetRequiredService<IStartingFleetPlanner>())));
    }
}
