using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal static partial class GameRuleComposition
{
    public static void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IActionConfigurationSource, DirectoryActionConfigurationSource>());
        StartingFleetComposition.Configure(services, configuration);
        services.TryAddSingleton(provider => GameObjectRuleSchema.Load(
            configuration["GameRules:ObjectSchema"] ?? GameObjectRuleSchema.DefaultPath,
            provider.GetServices<IGameObjectRuleValue>(), null, provider.GetRequiredService<IGameInputFacade>()));
        services.TryAddSingleton<IGameObjectRuleSchema>(provider => provider.GetRequiredService<GameObjectRuleSchema>());
        services.TryAddSingleton(provider => new GameRuleParameterCatalog(
            provider.GetServices<IGameRuleParameter>().Concat(
                provider.GetServices<RegisterIoCDependencyRuleCommand>().Select(command => command.Parameter).OfType<IGameRuleParameter>()),
            provider.GetRequiredService<IGameObjectRuleSchema>()));
        services.TryAddSingleton<IGameRuleValidation>(provider => provider.GetRequiredService<GameRuleParameterCatalog>());
        services.TryAddSingleton<IGameRuleInstallation>(provider => provider.GetRequiredService<GameRuleParameterCatalog>());
        services.TryAddSingleton<Func<string, IEnumerable<string>, IGameRulesRoom>>(provider =>
        {
            var validation = provider.GetRequiredService<IGameRuleValidation>();
            return (id, participants) => new GameRulesLobby(id, participants, validation);
        });
        services.TryAddSingleton(provider => new GameRuleRooms(
            provider.GetRequiredService<Func<string, IEnumerable<string>, IGameRulesRoom>>()));
        services.TryAddSingleton<IGameRuleRooms>(provider => provider.GetRequiredService<GameRuleRooms>());
    }

    public static void Install(IServiceProvider services)
    {
        var starter = Configure(services.GetServices<RegisterIoCDependencyRuleCommand>(),
            services.GetRequiredService<IGameRuleInstallation>(), services.GetServices<FleetContextOrder>(),
            services.GetRequiredService<BattleSimulationModule>(),
            services.GetServices<IActionConfigurationSource>().SelectMany(source => source.Read()));
        services.GetRequiredService<GameRuleRooms>().Bind((lobby, player, revision) => starter.Start(lobby, player, revision));
    }
}
