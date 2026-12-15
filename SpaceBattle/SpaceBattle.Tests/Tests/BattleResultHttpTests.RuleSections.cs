using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleResultHttpTests
{
    [Fact]
    public async Task Both_Players_See_The_Same_Expanded_Section_And_Conflicts_Do_Not_Change_The_Revision()
    {
        var section = new Mock<IGameRuleSection>();
        section.SetupGet(s => s.Name).Returns("duration");
        section.Setup(s => s.Expand(It.IsAny<object>())).Returns((object value) =>
            new Dictionary<string, object?> { ["Battle.Limits"] = value });
        await using var model = new Factory();
        await using var host = model.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddShared<IGameRuleSection>(section.Object)));
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        var path = $"/games/{GameId}/rules";
        using var lobby = await first.PostAsJsonAsync(path + "/lobby", new[] { "p1", "p2" });
        lobby.EnsureSuccessStatusCode();
        var limits = new { battleRounds = 17, projectileRounds = 3 };
        var body = CurrentBattleTestConfiguration.Rules(new { schemaVersion = 1, sections = new { duration = limits } });
        using var proposal = await first.PutAsJsonAsync(path, body);
        proposal.EnsureSuccessStatusCode();
        using var confirmation = await first.PostAsync(path + "/1/confirm", null);
        confirmation.EnsureSuccessStatusCode();
        body["parameters"] = new JsonObject { ["Battle.Limits"] = null };
        using var invalid = await second.PutAsJsonAsync(path, body);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        foreach (var player in new[] { first, second })
        {
            var agreed = await player.GetFromJsonAsync<JsonObject>(path);
            Assert.Equal(1, agreed!["revision"]!.GetValue<int>());
            Assert.Equal("p1", Assert.Single(agreed["confirmedBy"]!.AsArray())!.GetValue<string>());
            Assert.Equal(17, agreed["rules"]!["parameters"]!["Battle.Limits"]!["battleRounds"]!.GetValue<int>());
        }
        using var confirm = await second.PostAsync(path + "/1/confirm", null);
        confirm.EnsureSuccessStatusCode();
        using var start = await first.PostAsync(path + "/1/start", null);
        start.EnsureSuccessStatusCode();
    }
}
