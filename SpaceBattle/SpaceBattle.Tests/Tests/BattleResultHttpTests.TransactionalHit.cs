using App;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleResultHttpTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Stock_Hit_Commits_Or_Rolls_Back_All_Target_Writes_Before_Retirement(bool fail)
    {
        await using var root = new Factory();
        await using var host = root.WithWebHostBuilder(b => b.UseSetting("Transactions:Enabled", "true"));
        using var a = Player(host, "p1");
        using var b = Player(host, "p2");
        await Start(a, b, new { parameters = new Dictionary<string, bool> { ["Transactions.Enabled"] = true } });
        await Ship(a, "s1", "p1", 0);
        await Ship(b, "s2", "p2", 3, health: 1);
        var game = Assert.IsAssignableFrom<IManagedGameHost>(host.Services.GetRequiredService<IServerApplication>().Runtime.Find(GameId));
        await game.Enqueue(() =>
        {
            Tick();
            var items = Items();
            var target = items.Get("s2");
            var proxy = new Mock<IGameItem>();
            proxy.Setup(x => x.GetProperty(It.IsAny<string>())).Returns((string name) => target.GetProperty(name));
            var attempted = false;
            proxy.Setup(x => x.SetProperty(It.IsAny<string>(), It.IsAny<object>())).Callback((string name, object value) =>
            {
                if (name == "Destroyed" && Equals(value, true))
                {
                    attempted = true;
                    if (fail) throw new InvalidOperationException("audit-write");
                }
                target.SetProperty(name, value);
            });
            Assert.True(items.Remove("s2"));
            items.Add("s2", proxy.Object);
            var shot = AddProjectile(items.Get("s1"), new Vector(0, 0));
            var error = Record.Exception(Tick);
            Assert.True(attempted, error?.ToString() ?? "no contact");
            Assert.Equal(fail, error != null);
            var state = ((int)target.GetProperty("Health"), (bool)target.GetProperty("Destroyed"), items.GetSnapshot().Contains(shot));
            Assert.Equal(fail ? (1, false, true) : (0, true, false), state);
        }).WaitAsync(Timeout);
    }

    [Fact]
    public void Default_Plugin_Services_Run_The_Action_Once()
    {
        var services = new Mock<IGamePluginServices> { CallBase = true };
        var calls = 0;
        services.Object.ExecuteAction(() => calls++);
        Assert.Equal(1, calls);
    }
}
