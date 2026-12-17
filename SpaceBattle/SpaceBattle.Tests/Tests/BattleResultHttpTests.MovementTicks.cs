using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleResultHttpTests
{
    [Fact]
    public async Task Continuous_Movement_Stops_On_The_First_Unpaid_Tick()
    {
        await using var host = new Factory();
        using var a = Player(host, "p1");
        using var b = Player(host, "p2");
        await Start(a, b);
        await Ship(a, "s1", "p1", 0);
        await Ship(b, "s2", "p2", 100);
        await Game(host).Enqueue(() =>
        {
            Tick();
            var ship = Items().Get("s1");
            ship.SetProperty("Fuel", 2);
            Order("p1", "s1", "StartMovement");
            foreach (var (position, fuel) in new[] { (3, 1), (6, 0), (6, 0) })
            {
                Tick();
                Assert.Equal(new Vector(position, 0), ship.GetProperty("Position"));
                Assert.Equal(fuel, ship.GetProperty("Fuel"));
            }
            ship.SetProperty("Fuel", 1);
            Tick();
            Assert.Equal(new Vector(6, 0), ship.GetProperty("Position"));
            Assert.Equal(1, ship.GetProperty("Fuel"));
        }).WaitAsync(Timeout);
    }

    [Fact]
    public async Task A_Failure_After_The_Debit_Restores_Position_Fuel_And_Path()
    {
        await using var root = new Factory();
        await using var host = root.WithWebHostBuilder(b => b.UseSetting("Transactions:Enabled", "true"));
        using var a = Player(host, "p1");
        using var b = Player(host, "p2");
        await Start(a, b, new { parameters = new Dictionary<string, bool> { ["Transactions.Enabled"] = true } });
        await Ship(a, "s1", "p1", 0);
        await Ship(b, "s2", "p2", 100);
        var game = Assert.IsAssignableFrom<IManagedGameHost>(host.Services.GetRequiredService<IServerApplication>().Runtime.Find(GameId));
        await game.Enqueue(() =>
        {
            Tick();
            var ship = Items().Get("s1");
            ship.SetProperty("Fuel", 2);
            var proxy = new Mock<IGameItem>();
            proxy.Setup(x => x.GetProperty(It.IsAny<string>())).Returns((string name) => ship.GetProperty(name));
            var debited = false;
            proxy.Setup(x => x.SetProperty(It.IsAny<string>(), It.IsAny<object>())).Callback((string name, object value) =>
            {
                ship.SetProperty(name, value);
                if (name == "Fuel" && Equals(value, 1))
                {
                    debited = true;
                    throw new InvalidOperationException("debit");
                }
            });
            Assert.True(Items().Remove("s1"));
            Items().Add("s1", proxy.Object);
            Order("p1", "s1", "StartMovement");
            Tick();
            Assert.True(debited);
            Assert.Equal(2, ship.GetProperty("Fuel"));
            Assert.Equal(new Vector(0, 0), ship.GetProperty("Position"));
            Assert.False(App.Ioc.Resolve<Func<IGameItem, bool>>(MovementDependencies.HasPendingPath.Key)(proxy.Object));
        }).WaitAsync(Timeout);
    }
}
