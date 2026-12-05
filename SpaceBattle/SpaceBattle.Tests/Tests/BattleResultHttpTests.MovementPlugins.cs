using System.Text.Json.Nodes;
using System.Net;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleResultHttpTests
{
    [Fact]
    public async Task The_Same_Fleet_Order_Uses_One_Step_Until_A_Dll_Is_Activated_And_Restores_All_Pending_Steps()
    {
        await using var host = MultiStepMovementHost();
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        await Start(first, second);
        await Ship(first, "s1", "p1", 100);
        await Ship(second, "s2", "p2", 10);

        var game = Game(host);
        var originalGame = game.Game;
        var runner = game.Runner;
        var thread = game.Thread;
        await game.Enqueue(() =>
        {
            Tick();
            var ship = Items().Get("s2");
            Order("p2", "s2", "Movement");
            Assert.Throws<InvalidOperationException>(() => Order("p2", "s2", "Movement"));
            Assert.Equal(new Vector(13, 0), ship.GetProperty("Position"));
            Assert.Equal(int.MaxValue - 1, ship.GetProperty("Fuel"));
        }).WaitAsync(Timeout);
        await MultiStepMovementFixture.Activate(host, GameId, Timeout);

        await game.Enqueue(() =>
        {
            // Complete any pending stock interval before exercising the next one.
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
            Assert.Equal(int.MaxValue - 3, target.GetProperty("Fuel"));
            game.Game.Paused = true;
        }).WaitAsync(Timeout);
        Assert.Same(originalGame, game.Game);
        Assert.Same(runner, game.Runner);
        Assert.Same(thread, game.Thread);

        var store = new MemorySnapshotStore(new());
        var snapshots = await host.Application.Runtime.SnapshotAndStop(store).WaitAsync(Timeout);
        var extensions = JsonNode.Parse(snapshots[GameId])!["extensions"]!;
        Assert.Equal(MultiStepMovementFixture.Package, extensions["gamePlugins"]![0]!.GetValue<string>());
        Assert.Empty(extensions["actionRules"]!["movementSegments"]!.AsArray());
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

    private static Factory MultiStepMovementHost()
    {
        var host = new Factory();
        MultiStepMovementFixture.Configure(host);
        return host;
    }

    [Fact]
    public async Task A_Dll_Replaces_Motion_And_Collisions_Without_Using_Path_Records()
    {
        const string plugin = "TestPlugins/TeleportMotionPlugin.dll";
        await using var host = PluginHost(plugin);
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        using var admin = PluginAdmin(host);
        await Start(first, second);
        await Ship(first, "s1", "p1", 16);
        await Ship(second, "s2", "p2", 10);
        var hostGame = Game(host);
        var original = hostGame.Game;
        using var response = await admin.PutAsync($"/games/{GameId}/plugins/training-v1", null).WaitAsync(Timeout);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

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
        Assert.Empty(extensions["actionRules"]!["movementSegments"]!.AsArray());
        Assert.Equal("s2", Assert.Single(extensions["pluginState"]!["teleportArrivals"]!.AsArray())!.GetValue<string>());

        await using var restored = PluginHost(plugin);
        await restored.Application.Runtime.Restore(store).WaitAsync(Timeout);
        await Game(restored).Enqueue(() =>
        {
            Tick();
            Assert.Equal(true, Items().Get("s2").GetProperty("TeleportContact"));
        }).WaitAsync(Timeout);
    }
}
