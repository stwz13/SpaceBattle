using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins.PlayerMatchmaking;

public sealed class PlayerMatchmakingHostModule : IHttpHostModule
{
    public void Configure(IServiceCollection services, IConfiguration configuration)
    {
        var settings = configuration.GetSection("PlayerMatchmaking");
        if (!settings.GetValue<bool>("Enabled")) return;

        services.TryAddShared<IRegisteredPlayerStore>(_ =>
            new DirectoryPlayerStore(settings.GetValue("AccountsPath", "data/player-accounts")!));
        services.TryAddShared<IPasswordHasher<RegisteredPlayer>>(_ => new PasswordHasher<RegisteredPlayer>(
            Options.Create(new PasswordHasherOptions { IterationCount = 210_000 })));
        services.TryAddShared<PlayerAccounts>();
        services.TryAddShared<IAccountSessions>(_ => new AccountSessions(
            new EphemeralDataProtectionProvider().CreateProtector("SpaceBattle.PlayerMatchmaking.AccountSession.v1")
                .ToTimeLimitedDataProtector()));
        services.TryAddShared<CredentialRateLimit>();
        services.TryAddShared<IPairingStrategy, FirstWaitingOpponent>();
        services.TryAddShared<MatchFleetGrant>();
        services.AddShared<IBattleExtension>(provider => provider.GetRequiredService<MatchFleetGrant>());
        services.TryAddShared<IMatchLobbyFactory>(provider => new MatchLobbyFactory(
            provider.GetRequiredService<IGameRuleRooms>(), provider.GetRequiredService<MatchFleetGrant>().Add));
        services.TryAddShared<MatchmakingQueue>();
        services.TryAddEnumerable(SharedServices.Describe<IHttpRouteModule, PlayerAccountRoutes>());
        services.TryAddEnumerable(SharedServices.Describe<IHttpRouteModule, MatchmakingRoutes>());
    }
}
