using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using App;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleArchiveHttpTests
{
    private const string GameId = "battle-demo";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task A_Completed_Battle_Releases_The_Host_And_A_Stale_Snapshot_Cannot_Revive_It()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        var clock = new ManualClock();
        try
        {
            await using var source = new Factory(clock, new BattleLimits(5, 3)) { ArchivePath = path };
            using var first = Player(source, "p1");
            using var second = Player(source, "p2");
            await Start(first, second);
            await Ship(first, "s1", "p1", 0);
            await Ship(second, "s2", "p2", 10);
            await Eventually(async () => (await Result(first))?.HasStarted == true);

            var game = Game(source);
            var stale = new MemorySnapshotStore(new());
            stale.Save(GameId, await game.PauseAndSnapshot().WaitAsync(Timeout));
            await game.Resume().WaitAsync(Timeout);
            clock.Advance(5);
            await Eventually(() => Task.FromResult(!source.Application.Runtime.Games.Any(value => value.Id == GameId)));
            Assert.Equal(GameHostState.Stopped, game.State);
            Assert.True(File.Exists(path));
            var final = new BattleProgress(true, true, null);
            Assert.Equal(final, await Result(first));
            await Eventually(async () =>
            {
                using var oldLobby = await first.GetAsync($"/games/{GameId}/rules");
                return oldLobby.StatusCode == HttpStatusCode.NotFound;
            });

            await using var target = new Factory { ArchivePath = path, StartupGames = [GameId] };
            using var afterRestart = Player(target, "p1");
            await target.Application.Runtime.Restore(stale).WaitAsync(Timeout);
            Assert.DoesNotContain(target.Application.Runtime.Games, value => value.Id == GameId);
            Assert.Equal(final, await Result(afterRestart));
            Assert.Throws<InvalidOperationException>(() => target.Application.Runtime.Start(GameId));
            using var duplicate = await afterRestart.PostAsJsonAsync($"/games/{GameId}/rules/lobby", new[] { "p1", "p2" });
            Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public async Task A_Previously_Finished_Snapshot_Is_Archived_On_Restore()
    {
        var clock = new ManualClock();
        await using var source = new Factory(clock, new BattleLimits(1, 1));
        using var first = Player(source, "p1");
        using var second = Player(source, "p2");
        await Start(first, second);
        await Ship(first, "s1", "p1", 0);
        await Ship(second, "s2", "p2", 10);
        await Eventually(async () => (await Result(first))?.HasStarted == true);
        clock.Advance(1);
        var final = new BattleProgress(true, true, null);
        await Eventually(async () => await Result(first) == final);
        var snapshots = new MemorySnapshotStore(new());
        await source.Application.Runtime.SnapshotAndStop(snapshots).WaitAsync(Timeout);

        var archive = new SnapshotBattleResultStore(new MemorySnapshotStore(new()));
        await using var target = new Factory { ResultStore = archive };
        using var restored = Player(target, "p1");
        await target.Application.Runtime.Restore(snapshots).WaitAsync(Timeout);
        await Eventually(() => Task.FromResult(!target.Application.Runtime.Games.Any(game => game.Id == GameId)));
        Assert.Equal(new BattleOutcome(true, true, null), archive.Find(GameId));
        Assert.Equal(final, await Result(restored));
    }

    [Fact]
    public async Task A_Tick_Error_Archives_Only_The_Faulted_Game_And_Leaves_Its_Thread_Usable()
    {
        var archive = new SnapshotBattleResultStore(new MemorySnapshotStore(new()));
        await using var host = new Factory { ResultStore = archive, Detector = new BrokenCollisionDetector() };
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        await Start(first, second);
        await Ship(first, "s1", "p1", 0);
        await Ship(second, "s2", "p2", 20);
        var independent = host.Application.Runtime.Start("other");
        Assert.Same(Game(host).Thread, independent.Thread);
        await Eventually(async () => (await Result(first))?.HasStarted == true);
        await Shoot(first);
        await Eventually(() => Task.FromResult(!host.Application.Runtime.Games.Any(game => game.Id == GameId)));
        Assert.Equal(new BattleOutcome(true, true, null) { Failed = true }, await first.GetFromJsonAsync<BattleOutcome>($"/games/{GameId}/result"));
        Assert.Equal(GameHostState.Running, independent.State);
        Assert.True(await Read(independent, () => true));
    }

    [Fact]
    public async Task A_Failed_Archive_Write_Leaves_The_Final_Result_Available_From_The_Host()
    {
        var clock = new ManualClock();
        var store = new UnavailableResultStore();
        await using var host = new Factory(clock, new BattleLimits(1, 1)) { ResultStore = store };
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        await Start(first, second);
        await Ship(first, "s1", "p1", 0);
        await Ship(second, "s2", "p2", 10);
        await Eventually(async () => (await Result(first))?.HasStarted == true);
        clock.Advance(1);
        await store.WriteAttempted.Task.WaitAsync(Timeout);
        Assert.Equal(new BattleProgress(true, true, null), await Result(first));
        Assert.Equal(GameHostState.Running, Game(host).State);
    }

    [Fact]
    public async Task The_Stock_Schema_Restores_Ship_And_Tanker_Properties_When_Present()
    {
        await using var host = new Factory { UseStockSchema = true };
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        await Start(first, second);
        await Ship(first, "s1", "p1", 12);
        await Ship(second, "s2", "p2", 20);
        await Send(first, "CreateItem", new
        {
            id = "tanker", kind = "Tanker", properties = new Dictionary<string, object>
            {
                ["Owner"] = new { type = "string", value = "p1" },
                ["FuelReserve"] = new { type = "int", value = 40 },
            },
        });
        await Eventually(async () => (await Result(first))?.HasStarted == true);
        await Game(host).Enqueue(() => Assert.Equal(40, Items().Get("tanker").GetProperty("FuelReserve"))).WaitAsync(Timeout);
        var snapshots = new MemorySnapshotStore(new());
        await host.Application.Runtime.SnapshotAndStop(snapshots).WaitAsync(Timeout);
        await using var target = new Factory { UseStockSchema = true };
        using var restored = Player(target, "p1");
        await target.Application.Runtime.Restore(snapshots).WaitAsync(Timeout);
        await Game(target).Enqueue(() =>
        {
            Assert.Equal(new Vector(12, 0), Position("s1"));
            Assert.Equal(2, Items().Get("s1").GetProperty("Ammo"));
            Assert.Throws<KeyNotFoundException>(() => Items().Get("s1").GetProperty("Speed"));
            Assert.Equal(40, Items().Get("tanker").GetProperty("FuelReserve"));
        }).WaitAsync(Timeout);
    }

    [Fact]
    public async Task Fuel_Exhaustion_Stops_Movement_Without_Faulting_The_Battle()
    {
        var archive = new SnapshotBattleResultStore(new MemorySnapshotStore(new()));
        await using var host = new Factory { ResultStore = archive };
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        await Start(first, second);
        await Ship(first, "s1", "p1", 0);
        await Ship(second, "s2", "p2", 10);
        await Eventually(async () => (await Result(first))?.HasStarted == true);
        var game = Game(host);
        await game.Enqueue(() =>
        {
            var ship = Items().Get("s1");
            ship.SetProperty("Speed", 1);
            ship.SetProperty("Fuel", 0);
            ship.SetProperty("FuelConsumption", 1);
            Ioc.Resolve<LongOperationCommands>(MovementDependencies.CreateOperation, ship).Start.Execute();
        }).WaitAsync(Timeout);
        Assert.Equal(new Vector(0, 0), await Read(game, () => Position("s1")));
        Assert.Equal(new BattleProgress(true, false, null), await Result(first));
        Assert.Null(archive.Find(GameId));
    }

    private static Vector Position(string id) => (Vector)Items().Get(id).GetProperty("Position");

    private static async Task<T> Read<T>(IManagedGameHost game, Func<T> read)
    {
        T result = default!;
        await game.Enqueue(() => result = read()).WaitAsync(Timeout);
        return result;
    }

    private static async Task Start(HttpClient first, HttpClient second)
    {
        var path = $"/games/{GameId}/rules";
        using var lobby = await first.PostAsJsonAsync(path + "/lobby", new[] { "p1", "p2" });
        lobby.EnsureSuccessStatusCode();
        using var proposal = await first.PutAsJsonAsync(path, new Dictionary<string, string[]>());
        proposal.EnsureSuccessStatusCode();
        using var confirm1 = await first.PostAsync(path + "/1/confirm", null);
        using var confirm2 = await second.PostAsync(path + "/1/confirm", null);
        confirm1.EnsureSuccessStatusCode();
        confirm2.EnsureSuccessStatusCode();
        using var start = await first.PostAsync(path + "/1/start", null);
        start.EnsureSuccessStatusCode();
    }

    private static async Task Ship(HttpClient client, string id, string owner, int x) =>
        await Send(client, "CreateItem", new
        {
            id,
            kind = "Ship",
            properties = new Dictionary<string, object>
            {
                ["Owner"] = new { type = "string", value = owner },
                ["Position"] = new { type = "vector", value = new[] { x, 0 } },
                ["Direction"] = new { type = "angle", value = 0 },
                ["Destroyed"] = new { type = "bool", value = false },
                ["Health"] = new { type = "int", value = 10 },
                ["Ammo"] = new { type = "int", value = 2 },
                ["Fuel"] = new { type = "int", value = 5 },
                ["ProjectileSpeed"] = new { type = "int", value = 3 },
                ["ProjectileDamage"] = new { type = "int", value = 1 }
            }
        });

    private static Task Shoot(HttpClient client) => Send(client, FleetOrderCommand.Name, new { id = "s1", action = "Shooting" });

    private static async Task Send(HttpClient client, string command, object args)
    {
        using var response = await client.PostAsJsonAsync("/messages", new { gameId = GameId, command, args });
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    private static async Task Eventually(Func<Task<bool>> completed)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        while (!await completed())
            await Task.Delay(10, timeout.Token);
    }

    private static Task<BattleProgress?> Result(HttpClient client) => client.GetFromJsonAsync<BattleProgress>($"/games/{GameId}/result");

    private static IManagedGameHost Game(Factory host) =>
        Assert.IsAssignableFrom<IManagedGameHost>(host.Application.Runtime.Find(GameId));
    private static IGameItemStorage Items() => Ioc.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage);

    private static HttpClient Player(Factory host, string player, string game = GameId)
    {
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AuthenticationTests.Token(player, game));
        return client;
    }
}
