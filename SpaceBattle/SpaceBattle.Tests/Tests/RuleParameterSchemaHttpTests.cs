using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class StartingFleetHttpTests
{
    [Fact]
    public async Task New_Plugin_Declares_Fields_And_An_Older_Client_Can_Send_An_Unschematized_Rule()
    {
        await using var factory = new Factory(configure: builder => builder.WithTestPackage("new-settings", registration =>
        {
            var schema = RuleParameterSchema.Object("Настройки тестового пакета", new Dictionary<string, RuleParameterSchema>
            {
                ["count"] = RuleParameterSchema.Integer("Количество", 0, 4) with { Required = true, Unit = "шт." },
                ["active"] = RuleParameterSchema.Boolean("Активно") with { Required = true },
                ["name"] = RuleParameterSchema.String("Имя") with { Nullable = true },
                ["mode"] = RuleParameterSchema.Enum("Режим", new("fast", "Быстро"), new("slow", "Медленно")),
                ["extra"] = RuleParameterSchema.Json("Список")
            });
            registration.RegisterRuleParameter(new GamePluginRule("Plugin.New", schema,
                validate: value => { if (value.GetProperty("active").GetBoolean() && value.GetProperty("count").GetInt32() == 0)
                    throw new ArgumentException("An active setting must have a positive count."); }));
            registration.RegisterRuleParameter(new GamePluginRule("Legacy", value => _ = value.GetProperty("raw").GetInt32()));
            registration.RegisterRuleParameter(new GamePluginRule("Nullable", RuleParameterSchema.String("Nullable")
                with { Nullable = true, DefaultValue = JsonSerializer.SerializeToElement<object?>(null) }));
        }));
        using var player = Player(factory, "p1");
        using var opponent = Player(factory, "p2");
        var catalog = await player.GetFromJsonAsync<JsonElement>("/rule-library");
        Assert.Contains(catalog.GetProperty("plugins").EnumerateArray(), item => item.GetString() == "new-settings");
        var package = await player.GetFromJsonAsync<JsonElement>("/rule-library/plugins/new-settings");
        var rules = package.GetProperty("rules");
        Assert.Equal("new-settings", package.GetProperty("name").GetString());
        Assert.Equal("Legacy", rules[1].GetProperty("name").GetString());
        Assert.False(rules[1].TryGetProperty("schema", out _));
        Assert.False(rules[1].TryGetProperty("defaults", out _));
        Assert.Equal(JsonValueKind.Null, rules[2].GetProperty("defaults").ValueKind);
        var fields = rules[0].GetProperty("schema").GetProperty("fields");
        Assert.Equal(4, fields.GetProperty("count").GetProperty("maximum").GetInt32());
        Assert.True(fields.GetProperty("count").GetProperty("required").GetBoolean());
        Assert.Equal("fast", fields.GetProperty("mode").GetProperty("choices")[0].GetProperty("value").GetString());

        await OpenLobby(player);
        foreach (var invalid in new[] { "{}", "{\"count\":5,\"active\":false}", "{\"count\":0,\"active\":true}",
                     "{\"count\":1,\"active\":false,\"mode\":\"unknown\"}", "{\"count\":1,\"active\":0}",
                     "{\"count\":0,\"active\":false,\"name\":42}", "{\"count\":0,\"active\":false,\"stray\":true}" })
        {
            using var response = await player.PutAsJsonAsync(Rules, new
            {
                plugins = new[] { "new-settings" }, parameters = new Dictionary<string, JsonNode?> { ["Plugin.New"] = JsonNode.Parse(invalid) }
            });
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        var revision = await Propose(player, """
            {"parameters":{"Plugin.New":{"active":false,"count":0,"name":null,"mode":"fast","extra":[0]},"Legacy":{"raw":3}}}
            """, ["new-settings"]);
        await Respond(player, $"{revision}/confirm", HttpStatusCode.NoContent);
        await Respond(opponent, $"{revision}/confirm", HttpStatusCode.NoContent);
        await Respond(player, $"{revision}/start", HttpStatusCode.NoContent);
    }
}
