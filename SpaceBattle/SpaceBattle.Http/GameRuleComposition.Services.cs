using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal static partial class GameRuleComposition
{
    public static void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
        var limits = (configuration.GetSection("GameRules:Limits").Get<GameRuleLimits>() ?? new GameRuleLimits()).Checked();
        services.TryAddShared(provider => new GameRuleLibrary(provider.GetRequiredService<IGamePluginCatalog>(),
            limits, provider.GetServices<IGameRuleCheck>()));
        if (configuration["GameRules:ObjectSchema"] is { } schema)
        {
            services.TryAddShared(provider => GameRuleAdapterServices.LoadSchema(provider, schema));
            services.TryAddShared<IGameObjectRuleSchema>(provider => provider.GetRequiredService<GameObjectRuleSchema>());
        }
        services.TryAddShared(provider => new GameRuleParameterCatalog(
            provider.GetServices<IGameRuleParameter>().Concat(
                provider.GetServices<RegisterIoCDependencyRuleCommand>().Select(command => command.Parameter).OfType<IGameRuleParameter>()),
            provider.GetService<IGameObjectRuleSchema>()));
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
        services.TryAddShared<IGameRoomCleanup>(provider => provider.GetRequiredService<GameRuleRooms>());
        services.TryAddShared<IGameRuleRooms>(provider => provider.GetRequiredService<GameRuleRooms>());
    }

    public static void Install(IServiceProvider services)
    {
        new RegisterIoCDependencyCodeGeneration().Execute();
        var starter = Configure(services.GetServices<RegisterIoCDependencyRuleCommand>(),
            services.GetRequiredService<IGameRuleInstallation>(),
            services.GetServices<FleetContextOrder>(),
            services.GetServices<IActionConfigurationSource>().SelectMany(source => source.Read()),
            services.GetRequiredService<GameRuleLibrary>().Prepare);
        services.GetRequiredService<GameRuleRooms>().Bind((lobby, player, revision) => starter.Start(lobby, player, revision));
    }
}
