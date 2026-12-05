using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleResultHttpTests
{
    private const string PluginToken = "server-operator-token";
    private const string PluginPath = "TestPlugins/RepairPlugin.dll";
    private const string PluginSetting = "Server:GamePlugins:Packages:training-v1";

    [Fact]
    public async Task A_Dll_Extends_Future_Ticks_In_The_Same_Running_Game()
    {
        await using var host = PluginHost();
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        using var admin = PluginAdmin(host);
        await Start(first, second);
        await Ship(first, "s1", "p1", 0);
        await Ship(second, "s2", "p2", 100);
        var target = Game(host);
        var game = target.Game;
        var runner = target.Runner;
        var thread = target.Thread;
        await target.Enqueue(() => new RegisterIoCDependencyActionTransactions([]).Execute()).WaitAsync(Timeout);
        await Send(first, FleetOrderCommand.Name, new { id = "s1", action = "Rotation" });
        await target.Enqueue(() =>
        {
            var ship = Items().Get("s1");
            Assert.Equal(new Angle(4), ship.GetProperty("Direction"));
            Assert.Throws<KeyNotFoundException>(() => ship.GetProperty("TrainingBeacon"));
        }).WaitAsync(Timeout);

        var untouched = host.Application.Runtime.Start("ordinary");
        var stockRotate = GeneratedNames.CommandDependency(typeof(RotateCommand));
        await untouched.Enqueue(() =>
        {
            var item = new GameItem(new Dictionary<string, object> { ["Direction"] = new Angle(0), ["AngularVelocity"] = new Angle(4) });
            App.Ioc.Resolve<Lib.ICommand>(stockRotate, item).Execute();
            Assert.Equal(new Angle(4), item.GetProperty("Direction"));
        }).WaitAsync(Timeout);

        host.Services.GetRequiredService<IConfiguration>()[PluginSetting] = PluginPath;
        using var activated = await admin.PutAsync($"/games/{GameId}/plugins/training-v1", null).WaitAsync(Timeout);
        Assert.True(activated.StatusCode == HttpStatusCode.NoContent, await activated.Content.ReadAsStringAsync());
        await Send(first, FleetOrderCommand.Name, new { id = "s1", action = "Rotation" });
        await Eventually(async () =>
        {
            var beacon = false;
            await target.Enqueue(() => beacon = HasTrainingBeacon(Items().Get("s1"))).WaitAsync(Timeout);
            return beacon;
        });
        await target.Enqueue(() => Assert.Equal(new Angle(0), Items().Get("s1").GetProperty("Direction"))).WaitAsync(Timeout);
        await untouched.Enqueue(() =>
        {
            var item = new GameItem(new Dictionary<string, object> { ["Direction"] = new Angle(0), ["AngularVelocity"] = new Angle(4) });
            App.Ioc.Resolve<Lib.ICommand>(stockRotate, item).Execute();
            Assert.Equal(new Angle(4), item.GetProperty("Direction"));
        }).WaitAsync(Timeout);
        Assert.Same(game, target.Game);
        Assert.Same(runner, target.Runner);
        Assert.Same(thread, target.Thread);

        var store = new MemorySnapshotStore(new());
        var snapshots = await host.Application.Runtime.SnapshotAndStop(store).WaitAsync(Timeout);
        Assert.Equal("training-v1", JsonNode.Parse(snapshots[GameId])?["extensions"]?["gamePlugins"]?[0]?.GetValue<string>());
        await using var restarted = PluginHost(PluginPath);
        using var restoredPlayer = Player(restarted, "p1");
        await restarted.Application.Runtime.Restore(store).WaitAsync(Timeout);
        await Send(restoredPlayer, FleetOrderCommand.Name, new { id = "s1", action = "Rotation" });
        await Game(restarted).Enqueue(() => Assert.Equal(new Angle(4), Items().Get("s1").GetProperty("Direction"))).WaitAsync(Timeout);
    }

    [Fact]
    public async Task Invalid_Activation_Leaves_The_Previous_Collision_Phase_Running()
    {
        await using var host = PluginHost();
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        await Start(first, second);
        await Ship(first, "s1", "p1", 0);
        await Ship(second, "s2", "p2", 100);
        var game = Game(host);
        var collision = GamePluginPackage.Prepare("collision", [new CollisionPlugin(BattleMechanicDependencies.AfterCollisionsMacro)]);
        var invalid = GamePluginPackage.Prepare("invalid", [new CollisionPlugin(new GamePluginMacro("Plugins.MissingMacro"))]);
        await game.Enqueue(() => RegisterIoCDependencyGamePlugins.Activate(collision)).WaitAsync(Timeout);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            game.Enqueue(() => RegisterIoCDependencyGamePlugins.Activate(invalid)).WaitAsync(Timeout));
        Assert.Contains("Plugins.MissingMacro", error.Message);
        await game.Enqueue(() =>
        {
            Items().Get("s1").SetProperty("CollisionPhaseCalled", false);
            Tick();
            Assert.Equal(true, Items().Get("s1").GetProperty("CollisionPhaseCalled"));
        }).WaitAsync(Timeout);
    }

    [Fact]
    public async Task Only_The_Operator_Can_Activate_A_Configured_Valid_Dll()
    {
        await using var host = PluginHost();
        using var player = Player(host, "p1");
        using var admin = PluginAdmin(host);
        var runtime = host.Application.Runtime;
        runtime.Start(GameId);
        using var denied = await player.PutAsync($"/games/{GameId}/plugins/training-v1", null);
        using var missingGame = await admin.PutAsync("/games/missing/plugins/training-v1", null);
        using var unknownPackage = await admin.PutAsync($"/games/{GameId}/plugins/training-v1", null);
        using var missingDll = await admin.PutAsync($"/games/{GameId}/plugins/missing-dll", null);
        using var missingContract = await admin.PutAsync($"/games/{GameId}/plugins/no-module", null);
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingGame.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknownPackage.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, missingDll.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, missingContract.StatusCode);

        host.Services.GetRequiredService<IConfiguration>()[PluginSetting] = PluginPath;
        using var rejectedPhases = await admin.PutAsync($"/games/{GameId}/plugins/training-v1", null);
        Assert.Equal(HttpStatusCode.Conflict, rejectedPhases.StatusCode);
        Assert.Contains(BattleMechanicDependencies.AfterCollisions, await rejectedPhases.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Plugin_Activation_Is_Unavailable_Without_Operator_Configuration()
    {
        await using var host = new Factory();
        using var admin = PluginAdmin(host);
        using var disabled = await admin.PutAsync($"/games/{GameId}/plugins/training-v1", null);
        Assert.Equal(HttpStatusCode.NotFound, disabled.StatusCode);
    }

    [Fact]
    public async Task A_Dependent_Dll_Loads_Only_With_Its_Provider_And_Extends_An_Ordinary_Macro()
    {
        const string badge = "badge-v1";
        await using var host = PluginHost(PluginPath);
        var configuration = host.Services.GetRequiredService<IConfiguration>();
        configuration[$"Server:GamePlugins:Packages:{badge}"] = "TestPlugins/TrainingBadgePlugin.dll";
        configuration["Server:GamePlugins:Packages:training-conflict"] = PluginPath;
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        using var admin = PluginAdmin(host);
        await Start(first, second);
        await Ship(first, "s1", "p1", 0);
        await Ship(second, "s2", "p2", 100);
        var game = Game(host);
        using var metadata = await admin.GetAsync($"/rule-library/plugins/{badge}").WaitAsync(Timeout);
        metadata.EnsureSuccessStatusCode();
        var package = await metadata.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        Assert.Equal("training-v1", package.GetProperty("dependencies")[0].GetString());

        using var missing = await admin.PutAsync($"/games/{GameId}/plugins/{badge}", null).WaitAsync(Timeout);
        Assert.Equal(HttpStatusCode.Conflict, missing.StatusCode);
        Assert.Contains("requires package 'training-v1'", await missing.Content.ReadAsStringAsync());

        using var provider = await admin.PutAsync($"/games/{GameId}/plugins/training-v1", null).WaitAsync(Timeout);
        provider.EnsureSuccessStatusCode();
        using var added = await admin.PutAsync($"/games/{GameId}/plugins/{badge}", null).WaitAsync(Timeout);
        added.EnsureSuccessStatusCode();
        using var conflict = await admin.PutAsync($"/games/{GameId}/plugins/training-conflict", null).WaitAsync(Timeout);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);

        await game.Enqueue(() =>
        {
            var ship = new GameItem(new Dictionary<string, object>());
            App.Ioc.Resolve<Lib.ICommand>("Plugins.Training.MarkShip", ship).Execute();
            Assert.Equal(true, ship.GetProperty("TrainingBeacon"));
            Assert.Equal(true, ship.GetProperty("TrainingBadge"));
            Assert.Throws<ArgumentException>(() => App.Ioc.Resolve<Lib.ICommand>("Plugins.Training.MarkShip", "not a ship"));
        }).WaitAsync(Timeout);
    }

    [Fact]
    public async Task Lobby_Composes_Dlls_With_Their_Providers_Before_Dependents()
    {
        const string badge = "badge-v1";
        await using var host = PluginHost(PluginPath);
        host.Services.GetRequiredService<IConfiguration>()[$"Server:GamePlugins:Packages:{badge}"] =
            "TestPlugins/TrainingBadgePlugin.dll";
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        await Start(first, second, new { plugins = new[] { badge, "training-v1" }, availableActions = Array.Empty<string>() });

        await Game(host).Enqueue(() =>
        {
            Assert.Equal(["training-v1", badge], RegisterIoCDependencyGamePlugins.ReadConfiguration().Packages);
            var ship = new GameItem(new Dictionary<string, object>());
            App.Ioc.Resolve<Lib.ICommand>("Plugins.Training.MarkShip", ship).Execute();
            Assert.Equal(true, ship.GetProperty("TrainingBadge"));
        }).WaitAsync(Timeout);
    }

    private static Factory PluginHost(string? path = null)
    {
        var host = new Factory();
        var configuration = host.Services.GetRequiredService<IConfiguration>();
        configuration["Server:GamePlugins:AdminToken"] = PluginToken;
        configuration[PluginSetting] = path;
        configuration["Server:GamePlugins:Packages:missing-dll"] = "TestPlugins/not-found.dll";
        configuration["Server:GamePlugins:Packages:no-module"] = typeof(IGamePlugin).Assembly.Location;
        return host;
    }

    private static HttpClient PluginAdmin(Factory host)
    {
        var admin = host.CreateClient();
        admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", PluginToken);
        return admin;
    }

    private static bool HasTrainingBeacon(IGameItem item)
    {
        try { return Equals(item.GetProperty("TrainingBeacon"), true); }
        catch (KeyNotFoundException) { return false; }
    }

    private sealed class CollisionPlugin(GamePluginMacro macro) : IGamePlugin
    {
        public void Configure(IGamePluginRegistration registration) =>
            registration.RegisterMacroStep(macro, "Plugins.Tests.MarkCollision", (_, args) => new CallbackCommand(() =>
            {
                var items = (IReadOnlyCollection<IGameItem>)args[0];
                foreach (var item in items) item.SetProperty("CollisionPhaseCalled", true);
            }));
    }
}
