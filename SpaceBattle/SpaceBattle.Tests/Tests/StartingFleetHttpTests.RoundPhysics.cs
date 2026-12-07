using System.Net.Http.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using App;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class StartingFleetHttpTests
{
    [Fact]
    public async Task Projectiles_And_Ships_Share_Rounds_And_The_Limits_Count_Completed_Steps()
    {
        var bots = new RoundPhysicsLanguage();
        await using var factory = SessionFactory(bots);
        using var first = Player(factory, "p1");
        using var second = Player(factory, "p2");
        var rules = JsonNode.Parse(ProgramBattle)!;
        rules["parameters"]!["Battle.Limits"] = new JsonObject { ["battleRounds"] = 5, ["projectileRounds"] = 3 };
        rules["parameters"]!["Shooting.Projectile"] = new JsonObject { ["speed"] = 1, ["damage"] = 1 };
        await StartSessionGame(first, second, rules.ToJsonString());

        using var deadline = new CancellationTokenSource(Timeout);
        var reply = await bots.NextReply(deadline.Token);
        var game = factory.Game;
        await game.Execute(() =>
        {
            var target = Items().Get("fleet-2-1");
            target.SetProperty("Position", new Vector(3, 0));
            target.SetProperty("Direction", new Angle(0));
        }).WaitAsync(deadline.Token);
        reply.SetResult("""{"id":"fleet-2-1","action":"Movement"}""");

        reply = await bots.NextReply(deadline.Token);
        await AssertScene(1, 4, 0);
        await Task.Delay(150, deadline.Token);
        await AssertScene(1, 4, 0);
        reply.SetResult("""{"id":"fleet-2-1","action":"Movement"}""");

        reply = await bots.NextReply(deadline.Token);
        await AssertScene(2, 5, 1);
        reply.SetResult("""{"id":"fleet-2-1","action":"Movement"}""");

        reply = await bots.NextReply(deadline.Token);
        await AssertScene(3, 6, 2);
        reply.SetResult("null");

        reply = await bots.NextReply(deadline.Token);
        await AssertScene(4, 6, 3);
        reply.SetResult("null");

        JsonObject? result;
        do
        {
            await Task.Delay(20, deadline.Token);
            result = await first.GetFromJsonAsync<JsonObject>($"/games/{GameId}/result", deadline.Token);
        } while (result!["isFinished"]!.GetValue<bool>() == false);
        Assert.Null(result["winner"]);
        await game.Execute(() =>
        {
            Assert.Equal(5, Ioc.Resolve<IBattleRounds>(BattleRoundDependencies.Rounds.Key).Number);
            Assert.DoesNotContain(Items().GetSnapshot(), item => Equals(item.GetProperty("Kind"), "Projectile"));
        }).WaitAsync(deadline.Token);

        Task AssertScene(long round, int targetX, int projectileX) => game.Execute(() =>
        {
            Assert.Equal(round, Ioc.Resolve<IBattleRounds>(BattleRoundDependencies.Rounds.Key).Number);
            var target = Items().Get("fleet-2-1");
            Assert.Equal(new Vector(targetX, 0), target.GetProperty("Position"));
            Assert.Equal(false, target.GetProperty("Destroyed"));
            var projectile = Assert.Single(Items().GetSnapshot(), item => Equals(item.GetProperty("Kind"), "Projectile"));
            Assert.Equal(new Vector(projectileX, 0), projectile.GetProperty("Position"));
        }).WaitAsync(deadline.Token);
    }

    private sealed class RoundPhysicsLanguage : IPlayerProgramLanguage
    {
        private readonly Channel<TaskCompletionSource<string>> _replies = Channel.CreateUnbounded<TaskCompletionSource<string>>();
        private int _turn;
        public string Name => "session-test";

        public ValueTask<TaskCompletionSource<string>> NextReply(CancellationToken token) => _replies.Reader.ReadAsync(token);

        public async Task<string> Run(string source, ProgramTurn turn, CancellationToken cancellationToken)
        {
            if (turn.PlayerId == "p1")
                return Interlocked.Increment(ref _turn) == 1 ? """{"id":"fleet-1-1","action":"Shooting"}""" : "null";
            var reply = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            await _replies.Writer.WriteAsync(reply, cancellationToken);
            return await reply.Task.WaitAsync(cancellationToken);
        }
    }
}
