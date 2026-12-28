using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.PluginTests;

public sealed partial class CounterHttpTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    [Fact]
    public async Task Versioned_Counter_Snapshot_And_Uninterrupted_Game_Reach_The_Same_Count()
    {
        var storage = Path.Combine(AppContext.BaseDirectory, "counter-library", Guid.NewGuid().ToString("N"));
        var store = new MemorySnapshotStore(new());
        await using (var host = new Factory(storage, "empty"))
        {
            using var admin = host.CreateClient();
            admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Factory.OperatorToken);
            using var binary = new ByteArrayContent(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "TestPlugins", "CounterProbe.dll")));
            await Succeeds(admin.PutAsync("/rule-library/plugins/counter-v1", binary));
            using var alice = host.ClientFor("alice");
            const string rules = "/games/count/rules";
            await Succeeds(alice.PostAsJsonAsync(rules + "/lobby", new[] { "alice" }));
            await Succeeds(alice.PutAsJsonAsync(rules, new { actions = new { }, plugins = new[] { "counter-v1" } }));
            await Succeeds(alice.PostAsync(rules + "/1/confirm", null));
            await Succeeds(alice.PostAsync(rules + "/1/start", null));
            await Increment(host, 1);
            await host.App.Runtime.SnapshotAndStop(store).WaitAsync(Timeout);
            var loaded = Assert.Single(AppDomain.CurrentDomain.GetAssemblies(), assembly =>
                !assembly.IsDynamic && assembly.Location.StartsWith(storage, StringComparison.OrdinalIgnoreCase));
            Assert.Equal("CounterProbe", loaded.GetName().Name);
            Assert.Same(typeof(SpaceBattle.Contracts.IGameModule),
                Assert.Single(Assert.Single(loaded.GetExportedTypes()).GetInterfaces()));
        }
        await using var target = new Factory(storage, "other");
        using var client = target.ClientFor("alice");
        await target.App.Runtime.Restore(store).WaitAsync(Timeout);
        await Increment(target, 2);
        var state = await client.GetFromJsonAsync<JsonObject>("/games/count/state");
        Assert.Equal(2, state!["count"]!.GetValue<int>());
    }

    [Fact]
    public async Task Only_The_Participant_Can_Increment_Before_And_After_Restoration()
    {
        var storage = Path.Combine(AppContext.BaseDirectory, "counter-library", Guid.NewGuid().ToString("N"));
        var store = new MemorySnapshotStore(new());
        await using (var source = new Factory(storage, "empty"))
        {
            using var admin = source.CreateClient();
            admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Factory.OperatorToken);
            using var binary = new ByteArrayContent(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "TestPlugins", "CounterProbe.dll")));
            await Succeeds(admin.PutAsync("/rule-library/plugins/counter-v1", binary));
            using var alice = source.ClientFor("alice");
            const string rules = "/games/count/rules";
            await Succeeds(alice.PostAsJsonAsync(rules + "/lobby", new[] { "alice" }));
            await Succeeds(alice.PutAsJsonAsync(rules, new { actions = new { }, plugins = new[] { "counter-v1" } }));
            await Succeeds(alice.PostAsync(rules + "/1/confirm", null));
            await Succeeds(alice.PostAsync(rules + "/1/start", null));
            await Increment(source, 1);
            await source.App.Runtime.SnapshotAndStop(store).WaitAsync(Timeout);
        }
        await using var target = new Factory(storage, "other");
        using var client = target.CreateClient();
        await target.App.Runtime.Restore(store).WaitAsync(Timeout);
        await Increment(target, 2);
    }

    [Fact]
    public async Task Program_Orders_Reach_The_Counter_Without_A_Fleet_Module()
    {
        var storage = Path.Combine(AppContext.BaseDirectory, "counter-library", Guid.NewGuid().ToString("N"));
        await using var host = new Factory(storage, "empty", counterOrders: true);
        using var admin = host.CreateClient();
        admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Factory.OperatorToken);
        using var binary = new ByteArrayContent(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "TestPlugins", "CounterProbe.dll")));
        await Succeeds(admin.PutAsync("/rule-library/plugins/counter-v1", binary));
        using var alice = host.ClientFor("alice");
        const string rules = "/games/count/rules";
        await Succeeds(alice.PostAsJsonAsync(rules + "/lobby", new[] { "alice" }));
        await Succeeds(alice.PutAsJsonAsync(rules, new { actions = new { }, plugins = new[] { "counter-v1" } }));
        await Succeeds(alice.PostAsync(rules + "/1/confirm", null));
        await Succeeds(alice.PostAsync(rules + "/1/start", null));

        Assert.Empty(host.Services.GetServices<IGameOrderModule>());
        var flow = host.Services.GetRequiredService<IProgramOrderFlow>();
        var order = new ProgramOrder("total", "Count", null);
        var owner = new PlayerIdentity("alice", "count", false);
        Assert.Throws<ArgumentException>(() => flow.Dispatch(owner, order with { Action = "FleetOrder" }));
        Assert.True(flow.Dispatch(new PlayerIdentity("bob", "count", false), order));
        Assert.True(flow.Dispatch(owner, order));
        var game = host.App.Runtime.Games.Single(game => game.Id == "count");
        await game.Enqueue(() =>
        {
            Assert.False(ScopeExecution.TryResolve<object>(MessageDependencies.CommandKey("FleetOrder"), out _));
        }).WaitAsync(Timeout);
        var snapshot = JsonNode.Parse(await game.PauseAndSnapshot().WaitAsync(Timeout))!;
        Assert.Equal(1, snapshot["extensions"]!["pluginState"]!["counter"]!.GetValue<int>());
        await game.Resume().WaitAsync(Timeout);
    }

    [Theory]
    [InlineData("LampProbe.dll")]
    [InlineData("ProfileLampProbe.dll")]
    public async Task GameModuleContractTests_Lamp_Resumes_Without_Sharing_State_Or_Accepting_Strangers(string assembly)
    {
        var storage = Path.Combine(AppContext.BaseDirectory, "lamp-library", Guid.NewGuid().ToString("N"));
        var store = new MemorySnapshotStore(new());
        async Task Toggle(Factory host, bool expected)
        {
            using var alice = host.ClientFor("alice");
            using var bob = host.ClientFor("bob");
            var message = new { gameId = "count", command = "Toggle", args = new { id = "switch" } };
            await Succeeds(bob.PostAsJsonAsync("/messages", message));
            await Succeeds(alice.PostAsJsonAsync("/messages", message));
            var game = host.App.Runtime.Games.Single(g => g.Id == "count");
            await game.Enqueue(() => { }).WaitAsync(Timeout);
            var snapshot = JsonNode.Parse(await game.PauseAndSnapshot().WaitAsync(Timeout))!;
            Assert.Equal(expected, snapshot["extensions"]!["pluginState"]!["lamp"]!["lit"]!.GetValue<bool>());
            await game.Resume().WaitAsync(Timeout);
            var view = await alice.GetFromJsonAsync<JsonObject>("/games/count/state");
            Assert.Equal(expected, view!["lit"]!.GetValue<bool>());
        }

        await using (var source = new Factory(storage, "empty"))
        {
            using var admin = source.CreateClient();
            admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Factory.OperatorToken);
            using var binary = new ByteArrayContent(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "TestPlugins", assembly)));
            await Succeeds(admin.PutAsync("/rule-library/plugins/lamp", binary));
            using var alice = source.ClientFor("alice");
            const string rules = "/games/count/rules";
            await Succeeds(alice.PostAsJsonAsync(rules + "/lobby", new[] { "alice" }));
            await Succeeds(alice.PutAsJsonAsync(rules, new { actions = new { }, plugins = new[] { "lamp" } }));
            await Succeeds(alice.PostAsync(rules + "/1/confirm", null));
            await Succeeds(alice.PostAsync(rules + "/1/start", null));
            await Toggle(source, true);
            await source.App.Runtime.SnapshotAndStop(store).WaitAsync(Timeout);
        }
        await using var target = new Factory(storage, "other");
        using var client = target.CreateClient();
        await target.App.Runtime.Restore(store).WaitAsync(Timeout);
        await Toggle(target, false);
    }

    private static async Task Increment(Factory host, int expected)
    {
        using var alice = host.ClientFor("alice");
        using var bob = host.ClientFor("bob");
        var order = new { gameId = "count", command = "Increment", args = new { id = "total" } };
        using var denied = await bob.PostAsJsonAsync("/messages", order);
        Assert.Equal(HttpStatusCode.Accepted, denied.StatusCode);
        await Succeeds(alice.PostAsJsonAsync("/messages", order));
        var game = host.App.Runtime.Games.Single(game => game.Id == "count");
        await game.Enqueue(() => { }).WaitAsync(Timeout);
        var state = JsonNode.Parse(await game.PauseAndSnapshot().WaitAsync(Timeout))!["extensions"]!;
        Assert.Equal("counter-v1", Assert.Single(state["gamePlugins"]!.AsArray())!.GetValue<string>());
        Assert.Equal(expected, state["pluginState"]!["counter"]!.GetValue<int>());
        await game.Resume().WaitAsync(Timeout);
    }

    private static async Task Succeeds(Task<HttpResponseMessage> request)
    {
        using var response = await request.WaitAsync(Timeout);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    private sealed class Factory(string storage, string emptyGame, bool counterOrders = false) : WebApplicationFactory<HttpFixture>
    {
        public const string OperatorToken = "private-local-counter-probe-operator";
        public IServerApplication App => Services.GetRequiredService<IServerApplication>();

        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder.UseSetting("Server:Modules:FleetOrders", (!counterOrders).ToString())
                .ConfigureServices(services =>
                {
                    if (counterOrders) services.AddShared<IProgramOrderMapper, CounterOrderMapper>();
                })
                .ConfigureLogging(logging => logging.ClearProviders().AddConsole())
                .ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Server:World:Games:0"] = emptyGame,
                ["Server:Jwt:Secret"] = "local-counter-probe-only-signing-key-not-for-deployments",
                ["Server:Authorization:CommandTargets:Increment"] = "id",
                ["Server:Authorization:Players:alice:Items:0"] = "total",
                ["Server:Authorization:Players:bob:Items:0"] = "total",
                ["Server:Authorization:AllowedCommands:2"] = "Increment",
                ["Server:Authorization:CommandTargets:Toggle"] = "id",
                ["Server:Authorization:AllowedCommands:3"] = "Toggle",
                ["Server:Authorization:AllowedCommands:4"] = "Bid",
                ["Server:Authorization:CommandTargets:Bid"] = "id",
                ["Server:Authorization:Players:alice:Items:2"] = "seat1",
                ["Server:Authorization:Players:bob:Items:2"] = "seat2",
                ["Server:Authorization:Players:alice:Commands:2"] = "Bid",
                ["Server:Authorization:Players:bob:Commands:2"] = "Bid",
                ["Server:Authorization:Players:alice:Items:1"] = "switch",
                ["Server:Authorization:Players:bob:Items:1"] = "switch",
                ["Server:Authorization:Players:alice:Commands:1"] = "Toggle",
                ["Server:Authorization:Players:bob:Commands:1"] = "Toggle",
                ["Server:Authorization:Players:alice:Commands:0"] = "Increment",
                ["Server:Authorization:Players:bob:Commands:0"] = "Increment",
                ["Server:GamePlugins:AdminToken"] = OperatorToken,
                ["Server:GamePlugins:Storage"] = storage,
                ["Server:Snapshots:SnapshotOnStop"] = "false",
                ["Server:Snapshots:RestoreOnStart"] = "false"
            }));

        public HttpClient ClientFor(string player)
        {
            var client = CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
                Services.GetRequiredService<IPlayerTokenIssuer>().Issue(player, "count").AccessToken);
            return client;
        }
    }
}
