using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace SpaceBattle.Tests;

public sealed partial class BattleResultHttpTests
{
    [Fact]
    public async Task Only_Participants_Can_Preview_The_Current_Proposal_Without_Confirming_It()
    {
        await using var host = new Factory();
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        using var outsider = Player(host, "other");
        using var anonymous = host.CreateClient();
        var path = $"/games/{GameId}/rules";
        var preview = path + "/1/preview";
        using var lobby = await first.PostAsJsonAsync(path + "/lobby", new[] { "p1", "p2" });
        lobby.EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(preview)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await outsider.GetAsync(preview)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await first.GetAsync(preview)).StatusCode);

        var rules = CurrentBattleTestConfiguration.Rules(new
        {
            availableActions = new[] { "Rotation" },
            parameters = new Dictionary<string, object> { ["Battle.Limits"] = new { battleRounds = 50, projectileRounds = 5 } }
        });
        using var proposal = await first.PutAsJsonAsync(path, rules);
        proposal.EnsureSuccessStatusCode();
        var document = await second.GetFromJsonAsync<JsonObject>(preview);
        Assert.Equal(1, document!["revision"]!.GetValue<long>());
        Assert.Contains("battle-v1", document["plugins"]!.AsArray().Select(p => p!.GetValue<string>()));
        Assert.Contains("Ship", document["itemKinds"]!.AsArray().Select(k => k!.GetValue<string>()));
        Assert.Equal("Rotation", Assert.Single(document["actions"]!.AsObject()).Key);
        Assert.NotEmpty(document["actions"]!["Rotation"]!.AsArray());
        var defaults = document["defaultedParameters"]!.AsArray().Select(key => key!.GetValue<string>()).ToArray();
        Assert.DoesNotContain("Battle.Limits", defaults);
        Assert.Contains("Fleet.Starting", defaults);
        Assert.DoesNotContain("Shooting.Projectile", defaults);
        Assert.Contains("Shooting.Projectile", document["declaredParameters"]!.AsArray().Select(key => key!.GetValue<string>()));
        Assert.False(document["parameters"]!.AsObject().ContainsKey("Shooting.Projectile"));
        Assert.Equal(50, document["parameters"]!["Battle.Limits"]!["battleRounds"]!.GetValue<int>());
        Assert.True(JsonNode.DeepEquals(document, await first.GetFromJsonAsync<JsonObject>(preview)));
        Assert.Empty((await first.GetFromJsonAsync<JsonObject>(path))!["confirmedBy"]!.AsArray());
        Assert.DoesNotContain(host.Application.Runtime.Games, game => game.Id == GameId);

        using var updated = await second.PutAsJsonAsync(path, rules);
        updated.EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await first.GetAsync(preview)).StatusCode);
    }
}
