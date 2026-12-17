using Microsoft.Extensions.DependencyInjection;
using Moq;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleResultHttpTests
{
    [Fact]
    public async Task Profile_Order_Wins_Over_Package_Order_And_Skips_Unneeded_Factories()
    {
        var first = GamePluginService<ICollisionReaction>.Declare("Plugins.Reactions.First");
        var second = GamePluginService<ICollisionReaction>.Declare("Plugins.Reactions.Second");
        var selected = new Mock<ICollisionReaction>();
        var executions = 0;
        selected.Setup(r => r.Select(It.IsAny<IGameItem>(), It.IsAny<IGameItem>()))
            .Returns(new CallbackCommand(() => executions++));
        await using var root = new Factory();
        await using var host = root.WithWebHostBuilder(builder => builder
            .WithTestPackage("second", r => r.RegisterService(second, _ => throw new Exception("unreachable")))
            .WithTestPackage("first", r => r.RegisterService(first, _ => selected.Object))
            .WithTestPackage("order", r => RegisterIoCDependencyCollisionReactions.RegisterOrder(r, first, second)));
        using var a = Player(host, "p1");
        using var b = Player(host, "p2");
        await Start(a, b, new { plugins = new[] { "second", "first", "order" } });
        await Ship(a, "s1", "p1", 0);
        await Ship(b, "s2", "p2", 3);
        var game = Assert.IsAssignableFrom<IManagedGameHost>(host.Services.GetRequiredService<IServerApplication>().Runtime.Find(GameId));
        await game.Enqueue(() =>
        {
            Tick();
            var shot = AddProjectile(Items().Get("s1"), new Vector(0, 0));
            Tick();
            Assert.Equal(1, executions);
            Assert.Equal(10, Items().Get("s2").GetProperty("Health"));
            Assert.DoesNotContain(shot, Items().GetSnapshot());
        }).WaitAsync(Timeout);
    }
}
