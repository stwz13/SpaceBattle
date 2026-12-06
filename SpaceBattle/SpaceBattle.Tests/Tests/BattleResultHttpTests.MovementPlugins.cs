using System.Text.Json.Nodes;
using System.Net;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleResultHttpTests
{
    [Fact]
    public async Task Single_Step_Restore_Rejects_Two_Pending_Paths_For_The_Same_Item()
    {
        await using var source = new Factory();
        using var first = Player(source, "p1");
        using var second = Player(source, "p2");
        await Start(first, second);
        await Ship(first, "s1", "p1", 0);
        await Ship(second, "s2", "p2", 100);
        var game = Game(source);
        await game.Enqueue(() =>
        {
            Tick();
            Order("p1", "s1", "Movement");
            game.Game.Paused = true;
        }).WaitAsync(Timeout);

        var store = new MemorySnapshotStore(new());
        var snapshots = await source.Application.Runtime.SnapshotAndStop(store).WaitAsync(Timeout);
        var saved = JsonNode.Parse(snapshots[GameId])!;
        var paths = saved["extensions"]!["pluginState"]!["movementSegments"]!.AsArray();
        paths.Add(Assert.Single(paths)!.DeepClone());
        store.Save(GameId, saved.ToJsonString());

        await using var destination = new Factory();
        var error = await Assert.ThrowsAsync<FormatException>(() =>
            destination.Application.Runtime.Restore(store).WaitAsync(Timeout));
        Assert.Contains("one pending path per item", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_Host_Configured_Movement_Dll_Restores_All_Pending_Steps()
    {
        await using var host = MultiStepMovementHost();
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        await Start(first, second);
        await Ship(first, "s1", "p1", 100);
        await Ship(second, "s2", "p2", 10);

        var game = Game(host);
        await game.Enqueue(() =>
        {
            Tick();
            var target = Items().Get("s2");
            target.SetProperty("Position", new Vector(10, -15));
            target.SetProperty("Direction", new Angle(2));
            target.SetProperty("Speed", 10);
            var projectile = AddProjectile(Items().Get("s1"), new Vector(10, 0));
            App.Ioc.Resolve<ICommand>(MovementDependencies.RecordPath, projectile,
                new MovementSegment(new Vector(0, 0), new Vector(10, 0))).Execute();

            Order("p2", "s2", "Movement");
            Order("p2", "s2", "Movement");
            Assert.Equal(new Vector(10, 5), target.GetProperty("Position"));
            Assert.Equal(int.MaxValue - 2, target.GetProperty("Fuel"));
            game.Game.Paused = true;
        }).WaitAsync(Timeout);
        var store = new MemorySnapshotStore(new());
        var snapshots = await host.Application.Runtime.SnapshotAndStop(store).WaitAsync(Timeout);
        var extensions = JsonNode.Parse(snapshots[GameId])!["extensions"]!;
        Assert.Null(extensions["pluginState"]!["movementSegments"]);
        var paths = extensions["pluginState"]!["multiStepMovement"]!.AsArray();
        Assert.Equal(2, paths.Count(path => path!["ItemId"]!.GetValue<string>() == "s2"));

        await using var restored = MultiStepMovementHost();
        await restored.Application.Runtime.Restore(store).WaitAsync(Timeout);
        await Eventually(async () =>
        {
            var hit = false;
            await Game(restored).Enqueue(() => hit = Equals(Items().Get("s2").GetProperty("Health"), 9)).WaitAsync(Timeout);
            return hit;
        });
    }

    private static Factory MultiStepMovementHost() => new(pathPlugin: MultiStepMovementFixture.Path);

    [Theory]
    [InlineData(MultiStepMovementFixture.Path)]
    [InlineData("TestPlugins/TeleportMotionPlugin.dll")]
    public async Task Hot_Activation_Rejects_A_Movement_Dll_That_Claims_Stock_Keys(string plugin)
    {
        await using var host = PluginHost(plugin);
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        using var admin = PluginAdmin(host);
        await Start(first, second);
        await Ship(first, "s1", "p1", 100);
        await Ship(second, "s2", "p2", 10);

        using var response = await admin.PutAsync($"/games/{GameId}/plugins/training-v1", null).WaitAsync(Timeout);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("IoC key", await response.Content.ReadAsStringAsync());

        await Game(host).Enqueue(() =>
        {
            Tick();
            Order("p2", "s2", "Movement");
            Assert.Throws<InvalidOperationException>(() => Order("p2", "s2", "Movement"));
            Assert.Equal(new Vector(13, 0), Items().Get("s2").GetProperty("Position"));
        }).WaitAsync(Timeout);
    }

    [Fact]
    public async Task A_Host_Configured_Teleport_Dll_Uses_Arrivals_Without_Path_Records()
    {
        const string plugin = "TestPlugins/TeleportMotionPlugin.dll";
        await using var host = new Factory(pathPlugin: plugin);
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        await Start(first, second);
        await Ship(first, "s1", "p1", 16);
        await Ship(second, "s2", "p2", 10);
        var hostGame = Game(host);
        var original = hostGame.Game;

        await hostGame.Enqueue(() =>
        {
            Tick();
            Order("p2", "s2", "Movement");
            Order("p2", "s2", "Movement");
            Assert.Equal(new Vector(16, 0), Items().Get("s2").GetProperty("Position"));
            original.Paused = true;
        }).WaitAsync(Timeout);
        Assert.Same(original, Game(host).Game);

        var store = new MemorySnapshotStore(new());
        var snapshots = await host.Application.Runtime.SnapshotAndStop(store).WaitAsync(Timeout);
        var extensions = JsonNode.Parse(snapshots[GameId])!["extensions"]!;
        Assert.Null(extensions["pluginState"]!["movementSegments"]);
        Assert.Equal("s2", Assert.Single(extensions["pluginState"]!["teleportArrivals"]!.AsArray())!.GetValue<string>());

        await using var restored = new Factory(pathPlugin: plugin);
        await restored.Application.Runtime.Restore(store).WaitAsync(Timeout);
        await Game(restored).Enqueue(() =>
        {
            Tick();
            Assert.Equal(true, Items().Get("s2").GetProperty("TeleportContact"));
        }).WaitAsync(Timeout);
    }
}
