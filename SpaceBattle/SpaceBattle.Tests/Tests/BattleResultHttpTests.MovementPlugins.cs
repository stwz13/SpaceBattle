using System.Text.Json.Nodes;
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
            App.Ioc.Resolve<WorldMovementSegments>(WorldCollisionDependencies.MovementSegments)
                .Record(projectile, new Vector(0, 0), new Vector(10, 0));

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
        var paths = extensions["actionRules"]!["movementSegments"]!.AsArray();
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
}
