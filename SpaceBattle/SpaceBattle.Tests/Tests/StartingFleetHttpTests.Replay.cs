using System.Text.Json;
using System.Text.Json.Nodes;
using App;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class StartingFleetHttpTests
{
    [Fact]
    public async Task Replay_Detects_The_First_Changed_Order()
    {
        var baseline = await Replay("continuous", -1);
        var changed = await Replay("continuous", -1, changeSecond: true);
        Assert.Equal(2, baseline.Keys.First(tick => baseline[tick] != changed[tick]));
        Assert.Contains("Position", FirstDifference(JsonNode.Parse(baseline[2]), JsonNode.Parse(changed[2]), "$"));
    }

    [Theory]
    [InlineData("restore", 1)]
    [InlineData("restore", 2)]
    [InlineData("restore", 3)]
    [InlineData("transfer", 1)]
    [InlineData("transfer", 2)]
    [InlineData("transfer", 3)]
    public async Task Replay_Keeps_The_Same_World_After_Each_Tick(string mode, int boundary)
    {
        var expected = await Replay("continuous", -1);
        var actual = await Replay(mode, boundary);
        foreach (var (tick, frame) in expected)
        {
            if (frame == actual[tick]) continue;
            var path = FirstDifference(JsonNode.Parse(frame), JsonNode.Parse(actual[tick]), "$");
            Assert.Fail($"First difference after tick {tick} at {path}, last order {ReplayOrder(tick)}. Expected {frame}. Actual {actual[tick]}.");
        }
    }

    private static string FirstDifference(JsonNode? expected, JsonNode? actual, string path)
    {
        if (expected is JsonObject left && actual is JsonObject right)
            foreach (var key in left.Select(pair => pair.Key).Union(right.Select(pair => pair.Key)))
                if (!JsonNode.DeepEquals(left[key], right[key]))
                    return FirstDifference(left[key], right[key], $"{path}.{key}");
        if (expected is JsonArray a && actual is JsonArray b)
            foreach (var index in Enumerable.Range(0, Math.Min(a.Count, b.Count)))
                if (!JsonNode.DeepEquals(a[index], b[index]))
                    return FirstDifference(a[index], b[index], $"{path}[{index}]");
        return path;
    }

    private const string ShootOrder = """{"id":"fleet-1-1","action":"Shooting"}""";
    private static readonly Dictionary<int, string> ReplayOrders = new()
    {
        [1] = ShootOrder,
        [2] = """{"id":"fleet-1-1","action":"Movement"}""",
        [3] = ShootOrder
    };

    private static string ReplayOrder(int tick) => ReplayOrders.GetValueOrDefault(tick, "null");

    private static async Task<Dictionary<int, string>> Replay(string mode, int boundary, bool changeSecond = false)
    {
        var input = new ReplayLanguage();
        var resumed = new ReplayLanguage();
        // The replay driver deliberately holds the next reply while reading the frame.
        // Its own 20-second deadline must expire before an automatic empty turn.
        await using var source = SessionFactory(input, "00:00:25");
        await using var target = SessionFactory(resumed, "00:00:25");
        using var first = Player(source, "p1");
        using var second = Player(source, "p2");
        using var ready = target.CreateClient();
        var rules = JsonNode.Parse(ProgramBattle)!;
        rules["parameters"]!["Simulation.TicksPerRound"] = 1;
        rules["parameters"]!["Battle.Limits"] = new JsonObject { ["battleRounds"] = 4, ["projectileRounds"] = 6 };
        rules["parameters"]!["Shooting.Projectile"] = new JsonObject { ["speed"] = 1, ["damage"] = 1 };
        await StartSessionGame(first, second, rules.ToJsonString());

        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var token = deadline.Token;
        var active = source;
        var reply = await input.Next(token);
        var frames = new Dictionary<int, string>();
        foreach (var tick in Enumerable.Range(1, 4))
        {
            reply.SetResult(changeSecond && tick == 2 ? "null" : ReplayOrder(tick));
            if (tick < 4) reply = await input.Next(token);
            else
            {
                var finished = false;
                while (!finished)
                {
                    await active.Game.Execute(() => finished =
                        Ioc.Resolve<Func<BattleOutcome?>>(BattleMechanicDependencies.Outcome.Key)()?.IsFinished == true).WaitAsync(token);
                    if (!finished) await Task.Delay(10, token);
                }
            }
            await active.Game.Execute(() => frames.Add(tick, ReadReplayFrame(tick))).WaitAsync(token);
            if (tick != boundary) continue;

            var runtime = source.ServerApplication.Runtime;
            var destination = target.ServerApplication.Runtime;
            if (mode == "transfer")
                await runtime.Transfer(GameId, destination).WaitAsync(token);
            else
            {
                var store = new MemorySnapshotStore(new());
                store.Save(GameId, await source.Game.PauseAndSnapshot().WaitAsync(token));
                await destination.Restore(store).WaitAsync(token);
            }
            active = target;
            input = resumed;
            reply = await input.Next(token);
            await active.Game.Execute(() => Assert.Equal(frames[tick], ReadReplayFrame(tick))).WaitAsync(token);
        }
        return frames;
    }

    private static string ReadReplayFrame(int tick)
    {
        var clock = Ioc.Resolve<ISimulationClock>(SimulationDependencies.Clock.Key);
        Assert.Equal(tick, clock.Tick);
        var outcome = Ioc.Resolve<Func<BattleOutcome?>>(BattleMechanicDependencies.Outcome.Key)();
        var items = Items().GetSnapshot().OrderBy(item => (string)item.GetProperty("Id"), StringComparer.Ordinal).ToArray();
        Assert.Equal(tick < 3 ? 1 : 2, items.Count(item => Equals(item.GetProperty("Kind"), "Projectile")));
        string[] fields = ["Id", "Kind", "Owner", "Position", "Velocity", "Direction", "Health", "Destroyed", "Fuel", "Ammo", "Speed"];
        return JsonSerializer.Serialize(new
        {
            clock.Tick,
            Round = Ioc.Resolve<IBattleRounds>(BattleRoundDependencies.Rounds.Key).Number,
            Outcome = outcome,
            Objects = items.Select(item => fields.ToDictionary(name => name, name => GameItemProperties.Read(item, name))),
            Ids = Ioc.Resolve<IGameObjectIds>("Plugins.Projectile.Ids").Save()
        });
    }
}
