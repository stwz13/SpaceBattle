using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Lib;
using App;

namespace SpaceBattle.Tests;

public sealed partial class BattleResultHttpTests
{
    [Fact]
    public async Task Published_Dll_Generates_A_Backward_Move_With_Stock_Velocity_And_Tracks_Its_Path()
    {
        const string package = "reverse-move@1";
        await using var host = PluginHost();
        host.Services.GetRequiredService<IConfiguration>()["Server:GamePlugins:Storage"] =
            Path.Combine(Path.GetTempPath(), "spacebattle-test-rule-library", Guid.NewGuid().ToString("N"));
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        using var admin = PluginAdmin(host);
        await Start(first, second);
        await Ship(first, "s1", "p1", 100);
        await Ship(second, "s2", "p2", 10);

        using var dll = new StreamContent(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "TestPlugins", "ReverseMovementPlugin.dll")));
        using var published = await admin.PutAsync($"/rule-library/plugins/{package}", dll).WaitAsync(Timeout);
        Assert.True(published.StatusCode == HttpStatusCode.Created, await published.Content.ReadAsStringAsync());

        var game = Game(host);
        var original = game.Game;
        await game.Enqueue(() =>
        {
            Tick();
            Order("p2", "s2", "Movement");
            Assert.Equal(new Vector(13, 0), Items().Get("s2").GetProperty("Position"));
            Tick();
        }).WaitAsync(Timeout);

        using var activated = await admin.PutAsync($"/games/{GameId}/plugins/{package}", null).WaitAsync(Timeout);
        Assert.True(activated.StatusCode == HttpStatusCode.NoContent, await activated.Content.ReadAsStringAsync());
        await game.Enqueue(() =>
        {
            Tick();
            var ship = Items().Get("s2");
            Order("p2", "s2", "Movement");
            Assert.Equal(new Vector(10, 0), ship.GetProperty("Position"));
            Assert.True(Ioc.Resolve<Func<IGameItem, bool>>(MovementDependencies.HasPendingPath.Key)(ship));
        }).WaitAsync(Timeout);
        Assert.Same(original, Game(host).Game);
    }
}
