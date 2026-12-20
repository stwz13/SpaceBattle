using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class StartingFleetHttpTests
{
    [Fact]
    public async Task Slot_Properties_Override_Only_The_Selected_Item_And_Survive_Restore()
    {
        var proposal = JsonNode.Parse(Proposal)!;
        var fleet = proposal["parameters"]!["Fleet.Starting"]!;
        fleet["fleets"]!["p1"] = new JsonArray("fighter", "fighter", "tanker");
        fleet["overrides"] = JsonNode.Parse("""
            [{"player":"p1","slot":2,"properties":{"Fuel":7}},
             {"player":"p1","slot":3,"properties":{"FuelReserve":45}}]
            """);
        await using var source = new Factory();
        using var first = Player(source, "p1");
        using var second = Player(source, "p2");
        await OpenLobby(first);
        var revision = await Propose(first, proposal.ToJsonString());
        await Respond(first, $"{revision}/confirm", HttpStatusCode.NoContent);
        await Respond(second, $"{revision}/confirm", HttpStatusCode.NoContent);
        await Respond(first, $"{revision}/start", HttpStatusCode.NoContent);
        await source.Game.Enqueue(CheckFleet).WaitAsync(Timeout);
        var store = new MemorySnapshotStore(new());
        await source.ServerApplication.Runtime.SnapshotAndStop(store).WaitAsync(Timeout);
        await using var destination = new Factory(spareGame: "restored");
        using var ready = Player(destination, "p1");
        await destination.ServerApplication.Runtime.Restore(store).WaitAsync(Timeout);
        await destination.Game.Enqueue(CheckFleet).WaitAsync(Timeout);

        static void CheckFleet()
        {
            Assert.Equal(15, Items().Get("fleet-1-1").GetProperty("Fuel"));
            Assert.Equal(7, Items().Get("fleet-1-2").GetProperty("Fuel"));
            Assert.Equal(3, Items().Get("fleet-1-2").GetProperty("Ammo"));
            Assert.Equal(45, Items().Get("fleet-1-3").GetProperty("FuelReserve"));
            Assert.Equal(15, Items().Get("fleet-2-1").GetProperty("Fuel"));
        }
    }

    [Theory]
    [InlineData("""{"player":"other","slot":1,"properties":{"Fuel":5}}""")]
    [InlineData("""{"player":"p1","slot":0,"properties":{"Fuel":5}}""")]
    [InlineData("""{"player":"p1","slot":3,"properties":{"Fuel":5}}""")]
    [InlineData("""{"player":"p1","slot":1,"properties":{}}""")]
    [InlineData("""{"player":"p1","slot":1,"properties":null}""")]
    [InlineData("null")]
    [InlineData("""{"player":"p1","slot":1,"properties":{"Owner":"p2"}}""")]
    [InlineData("""{"player":"p1","slot":1,"properties":{"Fuel":101}}""")]
    [InlineData("""{"player":"p1","slot":1,"properties":{"Fuel":1}},{"player":"p1","slot":1,"properties":{"Ammo":2}}""")]
    public async Task Invalid_Slot_Preserves_Existing_Proposal(string entry)
    {
        await using var factory = new Factory();
        using var first = Player(factory, "p1");
        await OpenLobby(first);
        var revision = await Propose(first, Proposal);
        await Respond(first, $"{revision}/confirm", HttpStatusCode.NoContent);
        var proposal = JsonNode.Parse(Proposal)!;
        proposal["parameters"]!["Fleet.Starting"]!["overrides"] = JsonNode.Parse("[" + entry + "]");
        using var body = Json(proposal.ToJsonString());
        using var response = await first.PutAsync(Rules, body);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var current = await first.GetFromJsonAsync<JsonObject>(Rules);
        Assert.Equal(revision, current!["revision"]!.GetValue<long>());
        Assert.Equal("p1", Assert.Single(current["confirmedBy"]!.AsArray())!.GetValue<string>());
    }
}
