using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public sealed class GameLobbyHostModule : IHttpHostModule
{
    public void Configure(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddShared<IRuleConfirmationPolicy, UnanimousRuleConfirmation>();
        services.TryAddShared<Func<string, IEnumerable<string>, IGameRulesRoom>>(provider =>
        {
            var validation = provider.GetRequiredService<IGameRuleValidation>();
            var library = provider.GetRequiredService<GameRuleLibrary>();
            var policy = provider.GetRequiredService<IRuleConfirmationPolicy>();
            var checks = provider.GetServices<ILobbyRosterCheck>().ToArray();
            return (id, participants) => new GameRulesLobby(id, participants, validation, policy, checks)
            {
                ValidateConfiguration = rules => library.Prepare(rules),
            };
        });
        services.TryAddShared(provider => new GameRuleRooms(
            provider.GetRequiredService<Func<string, IEnumerable<string>, IGameRulesRoom>>()));
        services.TryAddShared<IGameRoomCleanup>(provider => provider.GetRequiredService<GameRuleRooms>());
        services.TryAddShared<IGameRuleRooms>(provider => provider.GetRequiredService<GameRuleRooms>());
        services.TryAddEnumerable(SharedServices.Describe<IHttpRouteModule, LobbyRoutes>());
        services.AddShared<IGameStartBinding>(provider => provider.GetRequiredService<GameRuleRooms>());
        services.TryAddShared(provider => new LiveRuleChanges(provider.GetRequiredService<IServerApplication>().Runtime,
            provider.GetRequiredService<GameRuleLibrary>().Prepare, provider.GetRequiredService<IGameRuleValidation>(),
            RegisterIoCDependencyGamePlugins.ReadConfiguration, RegisterIoCDependencyGamePlugins.Apply,
            provider.GetRequiredService<IRuleConfirmationPolicy>()));
        services.TryAddEnumerable(SharedServices.Describe<IHttpRouteModule, LiveRuleEndpoints>());
    }
}
