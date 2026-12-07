using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class StartingFleetHttpTests
{
    [Theory]
    [InlineData(null, 1)]
    [InlineData(3, 3)]
    public async Task Confirmed_Health_Reaches_Every_Fighter_And_Preserves_The_Catalog_Default(int? health, int expected)
    {
        await using var factory = new Factory();
        using var first = Player(factory, "p1");
        using var second = Player(factory, "p2");
        await OpenLobby(first);
        var rules = JsonNode.Parse(Proposal)!;
        if (health is { } value) rules["parameters"]!["Fleet.Starting"]!["initial"]!["fighter"]!["Health"] = value;
        var revision = await Propose(first, rules.ToJsonString());
        await Respond(first, $"{revision}/confirm", HttpStatusCode.NoContent);
        await Respond(second, $"{revision}/confirm", HttpStatusCode.NoContent);
        await Respond(first, $"{revision}/start", HttpStatusCode.NoContent);
        await factory.Game.Enqueue(() =>
        {
            Assert.Equal(expected, Items().Get("fleet-1-1").GetProperty("Health"));
            Assert.Equal(expected, Items().Get("fleet-2-1").GetProperty("Health"));
            Assert.Equal(1, Items().Get("fleet-1-2").GetProperty("Health"));
        }).WaitAsync(Timeout);
    }

    [Theory]
    [InlineData("fighter", "Health", "1.5", true)]
    [InlineData("fighter", "Health", "0", true)]
    [InlineData("fighter", "Health", "101", true)]
    [InlineData("fighter", "Health", "null", true)]
    [InlineData("fighter", "Health", "3", false)]
    [InlineData("tanker", "Health", "3", true)]
    [InlineData("fighter", "Position", "0", true)]
    [InlineData("fighter", "Destroyed", "false", true)]
    [InlineData("fighter", "Owner", "\"p1\"", true)]
    [InlineData("fighter", "ProjectileSpeed", "2", true)]
    public async Task Lobby_Rejects_An_Initial_Override_Outside_The_Selected_Configuration(string template,
        string property, string value, bool damage)
    {
        await using var factory = new Factory();
        using var player = Player(factory, "p1");
        await OpenLobby(player);
        var rules = FleetDraft(damage ? ["starting-fleet-v1", "damage-v1"] : ["starting-fleet-v1"]);
        rules["parameters"]!["Fleet.Starting"]!["initial"] = new JsonObject
        {
            [template] = new JsonObject { [property] = JsonNode.Parse(value) }
        };
        using var response = await player.PutAsJsonAsync(Rules, rules);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Metadata_Composes_New_And_Legacy_Initial_Properties_For_The_Chosen_Templates()
    {
        await using var factory = new Factory(configure: builder => builder.WithTestPackage("custom-fuel", registration =>
            registration.RegisterInitialProperty(new GamePluginInitialProperty("Fuel", ["Ship"],
                RuleParameterSchema.Integer("Топливо", 10, 200)))));
        using var client = Player(factory, "p1");
        var rules = FleetDraft(["starting-fleet-v1", "custom-fuel"]);
        var fields = await InitialFields(client, rules);
        Assert.False(fields.TryGetProperty("tanker", out _));
        var fighter = fields.GetProperty("fighter").GetProperty("fields");
        Assert.False(fighter.TryGetProperty("Health", out _));
        Assert.True(fighter.TryGetProperty("Ammo", out _));
        Assert.Equal(10, fighter.GetProperty("Fuel").GetProperty("minimum").GetInt32());
        Assert.Equal(100, fighter.GetProperty("Fuel").GetProperty("maximum").GetInt32());

        rules["plugins"]!.AsArray().Add("damage-v1");
        var health = (await InitialFields(client, rules)).GetProperty("fighter").GetProperty("fields").GetProperty("Health");
        Assert.Equal("integer", health.GetProperty("type").GetString());
        Assert.Equal("HP", health.GetProperty("unit").GetString());
        Assert.Equal(1, health.GetProperty("defaultValue").GetInt32());

        await OpenLobby(client);
        foreach (var (fuel, status) in new[] { (9, HttpStatusCode.BadRequest), (101, HttpStatusCode.BadRequest), (100, HttpStatusCode.OK) })
        {
            rules["parameters"]!["Fleet.Starting"]!["initial"] = new JsonObject { ["fighter"] = new JsonObject { ["Fuel"] = fuel } };
            using var proposal = await client.PutAsJsonAsync(Rules, rules);
            Assert.Equal(status, proposal.StatusCode);
        }
    }

    [Fact]
    public async Task Conflicting_Initial_Property_Providers_Are_Reported_In_The_Same_Order()
    {
        await using var factory = new Factory(configure: builder => builder.WithTestPackage("another-damage", registration =>
            registration.RegisterInitialProperty(new GamePluginInitialProperty("Health", ["Ship"], RuleParameterSchema.Integer("HP", 1, 2)))));
        using var client = factory.CreateClient();
        const string url = "/rule-library/describe";
        using var first = await client.PostAsJsonAsync(url, FleetDraft(["damage-v1", "another-damage"]));
        using var second = await client.PostAsJsonAsync(url, FleetDraft(["another-damage", "damage-v1"]));
        Assert.Equal(HttpStatusCode.BadRequest, first.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
        var error = await first.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains("Ship.Health", error.GetProperty("error").GetString());
        Assert.Equal(await first.Content.ReadAsStringAsync(), await second.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Metadata_Skips_Incompatible_And_Missing_Template_Properties()
    {
        await using var factory = new Factory(configure: builder => builder.WithTestPackage("custom-fields", registration =>
        {
            registration.RegisterInitialProperty(new GamePluginInitialProperty("Health", ["Ship"], RuleParameterSchema.String("Health")));
            registration.RegisterInitialProperty(new GamePluginInitialProperty("Power", ["Ship"], RuleParameterSchema.Integer("Power")));
        }));
        using var client = Player(factory, "p1");
        var rules = FleetDraft(["starting-fleet-v1", "custom-fields"]);
        var fighter = (await InitialFields(client, rules)).GetProperty("fighter").GetProperty("fields");
        Assert.False(fighter.TryGetProperty("Health", out _));
        Assert.False(fighter.TryGetProperty("Power", out _));
        Assert.True(fighter.TryGetProperty("Fuel", out _));
    }

    private static async Task<JsonElement> InitialFields(HttpClient client, JsonObject rules)
    {
        using var response = await client.PostAsJsonAsync("/rule-library/describe", rules);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        var metadata = await response.Content.ReadFromJsonAsync<JsonElement>();
        return metadata.GetProperty("rules")[0].GetProperty("schema").GetProperty("fields")
            .GetProperty("initial").GetProperty("fields");
    }

    private static JsonObject FleetDraft(string[] packages)
    {
        var rules = JsonNode.Parse("""
            {"parameters":{"Fleet.Starting":{"fleets":{"p1":["fighter"],"p2":["fighter"]}}}}
            """)!.AsObject();
        rules["plugins"] = JsonSerializer.SerializeToNode(packages);
        return rules;
    }
}
