using System.Net.Http.Json;
using System.Text.Json.Nodes;
using App;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class StartingFleetHttpTests
{
    [Fact]
    public async Task Zero_Ticks_Are_Rejected_Before_Starting_A_Game()
    {
        await using var factory = new Factory();
        using var first = Player(factory, "p1");
        await OpenLobby(first);
        using var invalid = Json("""{"parameters":{"Simulation.TicksPerRound":0}}""");
        using var response = await first.PutAsync(Rules, invalid);
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, response.StatusCode);
        Assert.DoesNotContain(factory.ServerApplication.Runtime.Games, game => game.Id == GameId);
    }

    [Fact]
    public async Task Each_Pair_Of_Programs_Releases_Exactly_One_Full_Round()
    {
        var bots = new RoundPhysicsLanguage();
        await using var factory = SessionFactory(bots);
        using var first = Player(factory, "p1");
        using var second = Player(factory, "p2");
        var rules = JsonNode.Parse(ProgramBattle)!;
        rules["parameters"]!["Simulation.TicksPerRound"] = 3;
        rules["parameters"]!["Battle.Limits"] = new JsonObject { ["battleRounds"] = 2, ["projectileRounds"] = 3 };
        rules["parameters"]!["Shooting.Projectile"] = new JsonObject { ["speed"] = 1, ["damage"] = 1 };
        await StartSessionGame(first, second, rules.ToJsonString());

        using var deadline = new CancellationTokenSource(Timeout);
        var reply = await bots.NextReply(deadline.Token);
        var game = factory.Game;
        await CheckClock(0, 0);
        reply.SetResult("null");
        reply = await bots.NextReply(deadline.Token);
        await CheckClock(1, 3);
        await game.Execute(() =>
        {
            var projectile = Assert.Single(Items().GetSnapshot(), item => Equals(item.GetProperty("Kind"), "Projectile"));
            Assert.Equal(new Vector(2, 0), projectile.GetProperty("Position"));
        }).WaitAsync(deadline.Token);
        reply.SetResult("null");
        while ((await first.GetFromJsonAsync<JsonObject>($"/games/{GameId}/result", deadline.Token))!["isFinished"]!.GetValue<bool>() == false)
            await Task.Delay(10, deadline.Token);
        await CheckClock(2, 6);

        Task CheckClock(long number, long tick) => game.Execute(() =>
        {
            var clock = Ioc.Resolve<ISimulationClock>(SimulationDependencies.Clock.Key);
            Assert.Equal(3, clock.TicksPerRound);
            Assert.Equal(tick, clock.Tick);
            Assert.Equal(number, Ioc.Resolve<IBattleRounds>(BattleRoundDependencies.Rounds.Key).Number);
        }).WaitAsync(deadline.Token);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Restore_Finishes_The_Interrupted_Round_Before_Requesting_Orders(bool legacyClock)
    {
        var original = new RoundPhysicsLanguage();
        await using var source = SessionFactory(original);
        using var first = Player(source, "p1");
        using var second = Player(source, "p2");
        var rules = JsonNode.Parse(ProgramBattle)!;
        rules["parameters"]!["Simulation.TicksPerRound"] = 3;
        await StartSessionGame(first, second, rules.ToJsonString());
        using var deadline = new CancellationTokenSource(Timeout);
        await original.NextReply(deadline.Token);
        var saved = JsonNode.Parse(await source.Game.PauseAndSnapshot().WaitAsync(deadline.Token))!;
        var state = saved["extensions"]!["pluginState"]!.AsObject();
        Assert.False(state.ContainsKey("battleClock"));
        if (legacyClock) state["battleClock"] = "04:00:00";
        // Model the boundary after a no-op first step without racing the server thread.
        var round = saved["extensions"]!["pluginState"]!["battleRound"]!;
        Assert.Equal(3, round["ticksPerRound"]!.GetValue<int>());
        round["tick"] = 1;
        var store = new MemorySnapshotStore(new());
        store.Save(GameId, saved.ToJsonString());

        var resumed = new RoundPhysicsLanguage();
        await using var destination = SessionFactory(resumed);
        using var ready = destination.CreateClient();
        await destination.ServerApplication.Runtime.Restore(store).WaitAsync(deadline.Token);
        await resumed.NextReply(deadline.Token);
        await destination.Game.Execute(() =>
        {
            Assert.Equal(TimeSpan.Zero, Ioc.Resolve<IBattleElapsed>(BattleMechanicDependencies.Clock.Key).Elapsed);
            Assert.Equal(3, Ioc.Resolve<ISimulationClock>(SimulationDependencies.Clock.Key).Tick);
            Assert.Equal(1, Ioc.Resolve<IBattleRounds>(BattleRoundDependencies.Rounds.Key).Number);
        }).WaitAsync(deadline.Token);
    }
}
