using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using App;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class AdditiveTransactionHttpTests
{
    private const string GameId = "transactions";
    private const string Rules = "/games/" + GameId + "/rules";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task A_Snapshot_Extension_Receives_One_Argument_And_Can_Run_After_Item_Restoration()
    {
        var snapshots = new MemorySnapshotStore(new());
        snapshots.Save("saved", """
            {
              "gameId": "saved",
              "items": [{ "id": "s1", "kind": "Ship", "properties": { "Fuel": { "type": "int", "value": 5 } } }],
              "extensions": { "test": { "item": "s1" } },
              "commands": []
            }
            """);
        var fuel = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var server = JwtServerComposition.Create(new ServerOptions
        {
            ModuleSettings = new JwtOptions { Secret = AuthenticationTests.Secret }.AsSettings(),
            Snapshots = { RestoreOnStart = true },
            World = { ItemKinds = new() { ["Ship"] = ["Fuel"] } }
        }, snapshots, configureCommands: () =>
        {
            object Create(object[] args)
            {
                var data = Assert.IsType<JsonObject>(Assert.Single(args));
                return new CallbackCommand(() =>
                    Ioc.Resolve<ICommandReceiver>(SerializationDependencies.AfterRestoreItems).Receive(new CallbackCommand(() =>
                    {
                        var items = Ioc.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage);
                        fuel.SetResult((int)items.Get(data["item"]!.GetValue<string>()).GetProperty("Fuel"));
                    })));
            }
            Ioc.Resolve<App.ICommand>("IoC.Register", "Serialization.RestoreExtension.test",
                (Func<object[], object>)Create).Execute();
        });
        await server.Start().WaitAsync(Timeout);
        try { Assert.Equal(5, await fuel.Task.WaitAsync(Timeout)); }
        finally { await server.Stop().WaitAsync(Timeout); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_Host_Only_Allows_Opting_In_When_Transactions_Are_Enabled(bool enabled)
    {
        using var host = new Factory(enabled);
        var parameter = Assert.Single(host.Services.GetServices<IGameRuleParameter>(),
            parameter => parameter.Name == "Transactions.Enabled");
        parameter.Validate(JsonSerializer.SerializeToElement(false));
        Action optIn = () => parameter.Validate(JsonSerializer.SerializeToElement(true));
        if (enabled)
            optIn();
        else
            Assert.Throws<ArgumentException>(optIn);
        Assert.Throws<ArgumentException>(() => parameter.Validate(JsonSerializer.SerializeToElement("true")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task An_Ordinary_Rule_Command_Rolls_Back_Through_FleetOrder_When_Enabled(bool enabled)
    {
        await using var host = new Factory(true);
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        using var lobby = await first.PostAsJsonAsync(Rules + "/lobby", new[] { "p1", "p2" });
        lobby.EnsureSuccessStatusCode();
        using var proposal = await first.PutAsJsonAsync(Rules, CurrentBattleTestConfiguration.Rules(new {
            parameters = new Dictionary<string, bool> { ["Transactions.Enabled"] = enabled }
        }, additionalPackages: ["test-transactions"]));
        proposal.EnsureSuccessStatusCode();
        using var firstConfirmation = await first.PostAsync(Rules + "/1/confirm", null);
        firstConfirmation.EnsureSuccessStatusCode();
        using var secondConfirmation = await second.PostAsync(Rules + "/1/confirm", null);
        secondConfirmation.EnsureSuccessStatusCode();
        using var start = await first.PostAsync(Rules + "/1/start", null);
        start.EnsureSuccessStatusCode();

        await Send(first, "CreateItem", Ship("atomic"));
        await Send(first, FleetOrderCommand.Name, new { id = "atomic", action = "Advance" });
        await Send(first, FleetOrderCommand.Name, new { id = "atomic", action = "Turn" });

        var game = Assert.IsAssignableFrom<IManagedGameHost>(
            host.Services.GetRequiredService<IServerApplication>().Runtime.Find(GameId));
        await game.Enqueue(() =>
        {
            var items = Ioc.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage);
            Assert.Same(items, Ioc.Resolve<IGameWorld>(GameWorldDependencies.Context).Storage);
            var atomic = Assert.IsType<GameItem>(items.Get("atomic"));
            Assert.Equal(new Vector(enabled ? 0 : 3, 0), atomic.GetProperty("Position"));
            Assert.Equal(new Angle(1), atomic.GetProperty("Direction"));
            Assert.Equal(false, atomic.GetProperty("Destroyed"));
            var move = Ioc.Resolve<global::Platform.Runtime.ICommand>("Commands.Action", "Advance", atomic);
            if (enabled) Assert.Throws<KeyNotFoundException>(move.Execute);
            else Assert.Throws<InvalidOperationException>(move.Execute);
            var startMoving = Ioc.Resolve<global::Platform.Runtime.ICommand>("Commands.Action", "StartThenFail", atomic);
            Assert.Throws<KeyNotFoundException>(startMoving.Execute);
            string? json = null;
            Ioc.Resolve<global::Platform.Runtime.ICommand>(SerializationDependencies.Snapshot, game.Game, (Action<string>)(value => json = value)).Execute();
            using var snapshot = JsonDocument.Parse(json!);
            var battle = snapshot.RootElement.GetProperty("extensions").GetProperty("pluginState");
            var paths = battle.GetProperty("movementSegments");
            Assert.Equal(!enabled, paths.EnumerateArray().Any(path => path.GetProperty("ItemId").GetString() == "atomic"));
            Assert.Equal(!enabled, battle.GetProperty("activeMovement").EnumerateArray().Any(item => item.GetString() == "atomic"));

            var projectile = new GameItem(new Dictionary<string, object> { ["Damage"] = 4 });
            var context = new CommandContext(new Dictionary<string, IGameItem> { ["Target"] = atomic, ["Source"] = projectile });
            Ioc.Resolve<global::Platform.Runtime.ICommand>(CommandContextDependencies.Action, "Hit", context).Execute();
            Assert.Equal(0, atomic.GetProperty("Health"));
            Assert.Equal(true, atomic.GetProperty("Destroyed"));
        }).WaitAsync(Timeout);
    }

    [Fact]
    public async Task Old_Ship_Snapshots_Get_The_Default_And_New_Snapshots_Preserve_It()
    {
        var store = new MemorySnapshotStore(new());
        store.Save("legacy", """
            {
              "gameId": "legacy",
              "items": [
                { "id": "active", "kind": "Ship", "properties": { "Fuel": { "type": "int", "value": 5 } } },
                { "id": "destroyed", "kind": "Ship", "properties": {
                  "Fuel": { "type": "int", "value": 1 }, "Destroyed": { "type": "bool", "value": true }
                } },
                { "id": "station", "kind": "Station", "properties": {} }
              ],
              "commands": []
            }
            """);
        var server = JwtServerComposition.Create(new ServerOptions
        {
            Threads = { ThreadCount = 1 },
            Snapshots = { RestoreOnStart = true },
            ModuleSettings = new JwtOptions { Secret = AuthenticationTests.Secret }.AsSettings(),
            World =
            {
                ItemKinds = new() { ["Ship"] = ["Fuel"], ["Station"] = [] },
                ItemKindDefinitionsPath = ItemKindDefinitionTestHost.SampleKinds
            }
        }, store);

        await server.Start().WaitAsync(Timeout);
        try
        {
            await Assert.IsAssignableFrom<IManagedGameHost>(server.Runtime.Find("legacy")).Enqueue(() =>
            {
                var items = Ioc.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage);
                Assert.Equal(false, items.Get("active").GetProperty("Destroyed"));
                Assert.Equal(true, items.Get("destroyed").GetProperty("Destroyed"));
                Assert.Throws<KeyNotFoundException>(() => items.Get("station").GetProperty("Destroyed"));
            }).WaitAsync(Timeout);

            var snapshots = await server.Runtime.SnapshotAndStop(store).WaitAsync(Timeout);
            using var snapshot = JsonDocument.Parse(snapshots["legacy"]);
            var items = snapshot.RootElement.GetProperty("items").EnumerateArray()
                .ToDictionary(item => item.GetProperty("id").GetString()!, item => item.GetProperty("properties"));
            Assert.False(items["active"].GetProperty("Destroyed").GetProperty("value").GetBoolean());
            Assert.True(items["destroyed"].GetProperty("Destroyed").GetProperty("value").GetBoolean());
            Assert.Equal(5, items["active"].GetProperty("Fuel").GetProperty("value").GetInt32());
            Assert.False(items["station"].TryGetProperty("Destroyed", out _));
        }
        finally
        {
            await server.Stop().WaitAsync(Timeout);
        }
    }

    private static HttpClient Player(Factory host, string player)
    {
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", AuthenticationTests.Token(player, GameId));
        return client;
    }

    private static async Task Send(HttpClient client, string command, object args)
    {
        using var response = await client.PostAsJsonAsync("/messages", new { gameId = GameId, command, args });
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    private static object Ship(string id) => new
    {
        id, kind = "Ship", properties = new Dictionary<string, object>
        {
            ["Owner"] = new { type = "string", value = "p1" },
            ["Position"] = new { type = "vector", value = new[] { 0, 0 } },
            ["Direction"] = new { type = "angle", value = 0 },
            ["Speed"] = new { type = "int", value = 3 },
            ["AngularVelocity"] = new { type = "angle", value = 1 },
            ["Fuel"] = new { type = "int", value = 5 },
            ["Health"] = new { type = "int", value = 3 },
            ["Destroyed"] = new { type = "bool", value = false }
        }
    };

    private sealed class Factory(bool enabled) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.WithLongRunningBattle().WithTestPackage("test-transactions", registration =>
            {
                const string advance = "Plugins.Tests.Advance";
                var burn = GeneratedNames.CommandDependency(typeof(BurnFuelCommand));
                var rotate = GeneratedNames.CommandDependency(typeof(RotateCommand));
                registration.RegisterCommand(advance, (game, args) =>
                    new AdvanceCommand(game.Resolve<IMoving>(GeneratedNames.AdapterDependency(typeof(IMoving)), args)));
                registration.RegisterAction(new GamePluginAction("Advance", [advance, burn], [advance, burn]));
                registration.RegisterAction(new GamePluginAction("StartThenFail", [MovementDependencies.Start, burn], [MovementDependencies.Start, burn]));
                registration.RegisterAction(new GamePluginAction("Turn", [rotate], [rotate]));
                registration.RegisterAction(new GamePluginAction("Hit", ["Context.Hit"], ["Context.Hit"])
                {
                    ContextOrder = new FleetContextOrder("Hit", "Source", ["Target"])
                });
            });
            builder.UseSetting("Transactions:Enabled", enabled.ToString());
            builder.ConfigureServices(services =>
            {
                services.AddShared(new ServerOptions
                {
                    ModuleSettings = new JwtOptions { Secret = AuthenticationTests.Secret }.AsSettings(),
                    Authorization =
                    {
                        AllowedCommands = ["CreateItem", FleetOrderCommand.Name],
                        CommandTargets = new() { ["CreateItem"] = "id", [FleetOrderCommand.Name] = "id" },
                        Players = new[] { "p1", "p2" }.ToDictionary(player => player, _ =>
                        new PlayerAccessOptions { Commands = ["CreateItem", FleetOrderCommand.Name], Items = ["*"] })
                    }
                });
            });
        }
    }

    private sealed class AdvanceCommand(IMoving moving) : global::Platform.Runtime.ICommand
    {
        public void Execute() => moving.Position = new Vector(3, 0);
    }
}
