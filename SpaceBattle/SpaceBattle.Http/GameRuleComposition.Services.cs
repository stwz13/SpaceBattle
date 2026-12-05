using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal static partial class GameRuleComposition
{
    public static void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddEnumerable(SharedServices.Describe<IActionConfigurationSource, DirectoryActionConfigurationSource>());
        StartingFleetComposition.Configure(services, configuration);
        services.TryAddShared(provider => new GameRuleLibrary(provider.GetRequiredService<IGamePluginCatalog>(),
            StockRuleActions.Describe(provider.GetServices<IActionConfigurationSource>().SelectMany(source => source.Read())),
            configuration.GetValue<bool>("GameRules:AllowLegacyActions")));
        services.TryAddShared(provider => GameObjectRuleSchema.Load(
            configuration["GameRules:ObjectSchema"] ?? GameObjectRuleSchema.DefaultPath,
            provider.GetServices<IGameObjectRuleValue>(), null, provider.GetRequiredService<IGameInputFacade>()));
        services.TryAddShared<IGameObjectRuleSchema>(provider => provider.GetRequiredService<GameObjectRuleSchema>());
        services.TryAddShared(provider => new GameRuleParameterCatalog(
            provider.GetServices<IGameRuleParameter>().Concat(
                provider.GetServices<RegisterIoCDependencyRuleCommand>().Select(command => command.Parameter).OfType<IGameRuleParameter>()),
            provider.GetRequiredService<IGameObjectRuleSchema>()));
        services.TryAddShared<IGameRuleValidation>(provider => provider.GetRequiredService<GameRuleParameterCatalog>());
        services.TryAddShared<IGameRuleInstallation>(provider => provider.GetRequiredService<GameRuleParameterCatalog>());
        services.TryAddShared<Func<string, IEnumerable<string>, IGameRulesRoom>>(provider =>
        {
            var validation = provider.GetRequiredService<IGameRuleValidation>();
            var library = provider.GetRequiredService<GameRuleLibrary>();
            return (id, participants) => new GameRulesLobby(id, participants, validation)
            {
                ValidateConfiguration = rules => library.Prepare(rules),
            };
        });
        services.TryAddShared(provider => new GameRuleRooms(
            provider.GetRequiredService<Func<string, IEnumerable<string>, IGameRulesRoom>>()));
        services.TryAddShared<IGameRuleRooms>(provider => provider.GetRequiredService<GameRuleRooms>());
    }

    public static void Install(IServiceProvider services)
    {
        var starter = Configure(services.GetServices<RegisterIoCDependencyRuleCommand>(),
            services.GetRequiredService<IGameRuleInstallation>(), services.GetServices<FleetContextOrder>(),
            services.GetRequiredService<BattleSimulationModule>(),
            services.GetServices<IActionConfigurationSource>().SelectMany(source => source.Read()),
            services.GetRequiredService<GameRuleLibrary>().Prepare);
        services.GetRequiredService<GameRuleRooms>().Bind((lobby, player, revision) => starter.Start(lobby, player, revision));
    }
}
