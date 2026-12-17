using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleResultHttpTests
{
    [Fact]
    public async Task Movement_Without_The_Fuel_Steps_Continues_At_Zero_Fuel()
    {
        await using var host = new Factory();
        host.Services.GetRequiredService<IConfiguration>()["Server:GamePlugins:Settings:movement-v1"] =
            """{"consumeFuel":false}""";
        using var a = Player(host, "p1");
        using var b = Player(host, "p2");
        await Start(a, b);
        await Ship(a, "s1", "p1", 0);
        await Ship(b, "s2", "p2", 100);
        await Game(host).Enqueue(() =>
        {
            Tick();
            var ship = Items().Get("s1");
            ship.SetProperty("Fuel", 0);
            Order("p1", "s1", "StartMovement");
            foreach (var x in new[] { 3, 6 })
            {
                Tick();
                Assert.Equal(new Vector(x, 0), ship.GetProperty("Position"));
                Assert.Equal(0, ship.GetProperty("Fuel"));
            }
        }).WaitAsync(Timeout);
    }

    [Fact]
    public void Automatic_Movement_Rules_Keep_Their_Predicate_And_Failure_Strategy()
    {
        IGameItem? failed = null;
        var item = new GameItem(new Dictionary<string, object>());
        var rule = new WorldMovementRule("Drift", candidate => ReferenceEquals(candidate, item), candidate => failed = candidate);
        Assert.True(rule.Applies(item));
        Assert.Equal("Drift", rule.Action);
        rule.OnFailure!(item);
        Assert.Same(item, failed);
        Assert.Throws<ArgumentException>(() => new WorldMovementRule(" ", _ => true));
        Assert.Throws<ArgumentNullException>(() => new WorldMovementRule("Drift", null!));
    }
}
