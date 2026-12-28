using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using SpaceBattle.Plugins;
using App;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class StartingFleetHttpTests
{
    private const string GameId = "fleet-match";
    private const string Rules = "/games/" + GameId + "/rules";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private const string Proposal = """
        {
          "parameters": {
            "Fleet.Starting": {
              "fleets": { "p2": ["fighter"], "p1": ["fighter", "tanker"] },
              "initial": { "fighter": { "Fuel": 15, "Ammo": 3 }, "tanker": { "FuelReserve": 80 } }
            },
            "Ship.Speed": 3
          }
        }
        """;

    [Fact]
    public async Task Start_Creates_Confirmed_Fleets_Only_Once_And_Restores_Their_Current_State()
    {
        await using var source = new Factory();
        using var first = Player(source, "p1");
        using var second = Player(source, "p2");
        await OpenLobby(first);
        var revision = await Propose(first, Proposal);
        await Respond(first, $"{revision}/confirm", HttpStatusCode.NoContent);
        await Respond(first, $"{revision}/start", HttpStatusCode.Conflict);
        Assert.DoesNotContain(source.BattleApplication.Runtime.Games, game => game.Id == GameId);

        await Respond(second, $"{revision}/confirm", HttpStatusCode.NoContent);
        await Task.WhenAll(Respond(first, $"{revision}/start", HttpStatusCode.NoContent),
            Respond(second, $"{revision}/start", HttpStatusCode.NoContent));
        var host = source.Game;
        await host.Enqueue(() =>
        {
            Assert.Equal(3, Items().GetSnapshot().Count);
            var fighter = Items().Get("fleet-1-1");
            Assert.Equal("p1", fighter.GetProperty("Owner"));
            Assert.Equal(15, fighter.GetProperty("Fuel"));
            Assert.Equal(3, fighter.GetProperty("Ammo"));
            Assert.Equal(new Vector(0, 0), fighter.GetProperty("Position"));
            var tanker = Items().Get("fleet-1-2");
            Assert.Equal("Tanker", tanker.GetProperty("Kind"));
            Assert.Equal("p1", tanker.GetProperty("Owner"));
            Assert.Equal(new Vector(0, 2), tanker.GetProperty("Position"));
            Assert.Equal(80, tanker.GetProperty("FuelReserve"));
            var opponent = Items().Get("fleet-2-1");
            Assert.Equal("p2", opponent.GetProperty("Owner"));
            Assert.Equal(new Vector(20, 0), opponent.GetProperty("Position"));
            Assert.Equal(new Angle(4), opponent.GetProperty("Direction"));
        }).WaitAsync(Timeout);

        await Send(first, "FleetOrder", new { id = "fleet-1-1", action = "Rotation" });
        await Send(first, "FleetOrder", new { id = "fleet-1-1", action = "Rotation" });
        await Send(first, "FleetOrder", new
        {
            id = "fleet-1-2", action = "Refuel", roles = new Dictionary<string, string> { ["Target"] = "fleet-1-1" },
        });
        await Send(first, "FleetOrder", new { id = "fleet-2-1", action = "Rotation" });
        await TryCreateItem(first);
        await host.Enqueue(() =>
        {
            var fighter = Items().Get("fleet-1-1");
            Assert.Equal(new Angle(2), fighter.GetProperty("Direction"));
            var velocity = Ioc.Resolve<IMoving>(GeneratedNames.AdapterDependency(typeof(IMoving)), fighter).Velocity;
            Assert.Equal(new Vector(0, 3), velocity);
            Assert.Equal(35, fighter.GetProperty("Fuel"));
            Assert.Equal(60, Items().Get("fleet-1-2").GetProperty("FuelReserve"));
            Assert.Equal(new Angle(4), Items().Get("fleet-2-1").GetProperty("Direction"));
            Assert.Equal(3, Items().GetSnapshot().Count);
            fighter.SetProperty("Fuel", 7);
        }).WaitAsync(Timeout);

        var snapshots = new MemorySnapshotStore(new());
        await source.BattleApplication.Runtime.SnapshotAndStop(snapshots).WaitAsync(Timeout);
        await using var destination = new Factory(spareGame: "restore-host");
        using var recovered = Player(destination, "p1");
        await destination.BattleApplication.Runtime.Restore(snapshots).WaitAsync(Timeout);
        await TryCreateItem(recovered);
        await destination.Game.Enqueue(() =>
        {
            Assert.Equal(3, Items().GetSnapshot().Count);
            var fighter = Items().Get("fleet-1-1");
            Assert.Equal(7, fighter.GetProperty("Fuel"));
            Assert.Equal(3, fighter.GetProperty("Ammo"));
            Assert.Equal(new Angle(2), fighter.GetProperty("Direction"));
            Assert.Equal("p2", Items().Get("fleet-2-1").GetProperty("Owner"));
        }).WaitAsync(Timeout);
    }

    [Theory]
    [InlineData("{\"fleets\":{\"p1\":[],\"p2\":[\"fighter\"]}}")]
    [InlineData("{\"fleets\":{\"p1\":[\"fighter\",\"fighter\",\"fighter\",\"fighter\",\"fighter\"],\"p2\":[\"fighter\"]}}")]
    [InlineData("{\"fleets\":{\"p1\":[\"fighter\",\"unknown\"],\"p2\":[\"fighter\"]}}")]
    [InlineData("{\"fleets\":{\"p1\":[\"fighter\"],\"p2\":[\"fighter\"]},\"initial\":{\"tanker\":{\"FuelReserve\":20}}}")]
    [InlineData("{\"fleets\":{\"p1\":[\"fighter\"],\"p2\":[\"fighter\"]},\"initial\":{\"fighter\":{\"Fuel\":101}}}")]
    [InlineData("{\"fleets\":{\"p1\":[\"fighter\"],\"p2\":[\"fighter\"]},\"initial\":{\"fighter\":{\"Owner\":1}}}")]
    [InlineData("{\"fleets\":{\"p1\":[\"fighter\",\"tanker\"],\"p2\":[\"fighter\"]},\"initial\":{\"fighter\":{\"Health\":0}}}")]
    [InlineData("{\"fleets\":{\"p1\":[\"fighter\",\"tanker\"],\"p2\":[\"fighter\"]},\"initial\":{\"tanker\":{\"Health\":101}}}")]
    public async Task Invalid_Fleet_Does_Not_Replace_The_Previous_Proposal(string fleet)
    {
        await using var factory = new Factory();
        using var first = Player(factory, "p1");
        await OpenLobby(first);
        var revision = await Propose(first, Proposal);
        await Respond(first, $"{revision}/confirm", HttpStatusCode.NoContent);
        using var body = Json("{\"parameters\":{\"Fleet.Starting\":" + fleet + "}}");
        using var bad = await first.PutAsync(Rules, body);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        var current = await first.GetFromJsonAsync<JsonElement>(Rules);
        Assert.Equal(revision, current.GetProperty("revision").GetInt64());
        Assert.Equal("p1", Assert.Single(current.GetProperty("confirmedBy").EnumerateArray()).GetString());
    }

    [Fact]
    public async Task A_Server_Template_Can_Add_A_New_Object_Kind_Without_A_New_Class()
    {
        var path = Path.GetTempFileName();
        try
        {
            var text = await File.ReadAllTextAsync(StartingFleetCatalog.DefaultPath);
            await File.WriteAllTextAsync(path, text.Replace("\"Tanker\"", "\"Probe\"", StringComparison.Ordinal));
            var catalog = StartingFleetCatalog.Load(path, ["Ship", "Tanker"], GameInputFacade.Default, []);
            await using var factory = new Factory(new StartingFleetPlanner(catalog), probeKind: true);
            using var first = Player(factory, "p1");
            using var second = Player(factory, "p2");
            await OpenLobby(first);
            const string noShip = """
                {"parameters":{"Fleet.Starting":{"fleets":{"p1":["tanker"],"p2":["fighter"]}}}}
                """;
            using var body = Json(noShip);
            using var rejected = await first.PutAsync(Rules, body);
            Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
            var revision = await Propose(first, Proposal, ["test-fleet-probe"]);
            await Respond(first, $"{revision}/confirm", HttpStatusCode.NoContent);
            await Respond(second, $"{revision}/confirm", HttpStatusCode.NoContent);
            await Respond(first, $"{revision}/start", HttpStatusCode.NoContent);
            await factory.Game.Enqueue(() =>
            {
                var probe = Items().Get("fleet-1-2");
                Assert.Equal("Probe", probe.GetProperty("Kind"));
                Assert.Equal(80, probe.GetProperty("FuelReserve"));
            }).WaitAsync(Timeout);
            await factory.BattleApplication.Runtime.SnapshotAndStop(new MemorySnapshotStore(new())).WaitAsync(Timeout);
        }
        finally { File.Delete(path); }
    }

    private static HttpClient Player(Factory factory, string id)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AuthenticationTests.Token(id, GameId));
        return client;
    }

    private static async Task OpenLobby(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync(Rules + "/lobby", new[] { "p1", "p2" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private static async Task<long> Propose(HttpClient client, string proposal, IEnumerable<string>? additionalPackages = null)
    {
        using var body = Json(proposal, additionalPackages);
        using var response = await client.PutAsync(Rules, body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("revision").GetInt64();
    }

    private static StringContent Json(string text, IEnumerable<string>? additionalPackages = null) => new(
        CurrentBattleTestConfiguration.Rules(JsonNode.Parse(text), additionalPackages: additionalPackages).ToJsonString(), Encoding.UTF8, "application/json");

    private static async Task Respond(HttpClient client, string route, HttpStatusCode status)
    {
        using var response = await client.PostAsync(Rules + "/" + route, null);
        Assert.Equal(status, response.StatusCode);
    }

    private static async Task Send(HttpClient client, string command, object args)
    {
        using var response = await client.PostAsJsonAsync("/messages", new { gameId = GameId, command, args });
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    private static Task TryCreateItem(HttpClient client) => Send(client, "CreateItem", new
    {
        id = "extra", kind = "Ship",
        properties = new Dictionary<string, object> { ["Owner"] = new { type = "string", value = "p1" } },
    });

    private static IGameItemStorage Items() => Ioc.Resolve<IGameWorld>(GameWorldDependencies.Context).Storage;

    private sealed class Factory(IStartingFleetPlanner? planner = null, string spareGame = "source-host", bool probeKind = false,
        Action<IWebHostBuilder>? configure = null) : WebApplicationFactory<HttpFixture>
    {
        public IBattleApplication BattleApplication => Services.GetRequiredService<IBattleApplication>();
        public IManagedGameHost Game => Assert.IsAssignableFrom<IManagedGameHost>(BattleApplication.Runtime.Find(GameId));

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.WithLongRunningBattle();
            configure?.Invoke(builder);
            if (planner is not null)
                builder.WithTestPackage(GamePluginPackage.Prepare("starting-fleet-v1", [new StartingFleetPlugin(planner)]));
            if (probeKind)
                builder.WithTestPackage("test-fleet-probe", registration => registration.RegisterItemKind(
                    new GamePluginItemKind("Probe", ["Owner", "Position", "Direction", "Destroyed", "FuelReserve"], true)));
            builder.ConfigureAppConfiguration((_, configuration) =>
            {
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Server:Jwt:Secret"] = AuthenticationTests.Secret,
                    ["Server:World:Games:0"] = spareGame,
                    ["Server:Snapshots:SnapshotOnStop"] = "false",
                    ["Server:Snapshots:RestoreOnStart"] = "false",
                    ["Server:Authorization:Players:p1:Commands:0"] = "FleetOrder",
                    ["Server:Authorization:Players:p1:Commands:1"] = "CreateItem",
                    ["Server:Authorization:Players:p1:Items:0"] = "*",
                    ["Server:Authorization:Players:p2:Commands:0"] = "FleetOrder",
                    ["Server:Authorization:Players:p2:Items:0"] = "*",
                });
            });
        }
    }
}
