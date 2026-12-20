using App;
using App.Scopes;
using Microsoft.AspNetCore.Http;
using SpaceBattle.Lib;
using SpaceBattle.Plugins.BattlePlayback;

namespace SpaceBattle.PluginTests;

public sealed class BattleAbortContractTests
{
    [Fact]
    public void Abort_requires_membership_both_services_and_an_active_battle()
    {
        new InitCommand().Execute();
        var scope = new GameScope(Ioc.Resolve<object>("IoC.Scope.Create"));
        using var entered = scope.Enter();
        var player = new PlayerIdentity("p", "game", false);
        var request = new BattleAbortRequest();
        BattleOutcome? current = null;

        void Check(int status)
        {
            var result = Assert.IsAssignableFrom<IStatusCodeHttpResult>(BattlePlaybackRoutes.Abort(player));
            Assert.Equal(status, result.StatusCode);
            Assert.Equal(status == 202, request.Requested);
        }

        Check(403);
        Register(GamePluginDependencies.Participants, new[] { "p" });
        Check(404);
        Register(BattleMechanicDependencies.Outcome.Key, (Func<BattleOutcome?>)(() => current));
        Check(404);
        Register(BattleAbortPlugin.Abort.Key, request);
        Check(409);
        current = new BattleOutcome(false, false, null);
        Check(409);
        current = new BattleOutcome(true, true, null);
        Check(409);
        current = new BattleOutcome(true, false, null);
        Check(202);
    }

    private static void Register(string key, object value) =>
        Ioc.Resolve<App.ICommand>("IoC.Register", key, (Func<object[], object>)(_ => value)).Execute();
}
