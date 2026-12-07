using System.Net;
using System.Text.Json.Nodes;

namespace SpaceBattle.Tests;

public sealed partial class StartingFleetHttpTests
{
    [Theory]
    [InlineData(false, 1, 1)]
    [InlineData(true, 100, 5)]
    public async Task Start_Applies_Health_To_Every_Ship_Of_The_Selected_Template(
        bool specifyHealth, int fighterHealth, int tankerHealth)
    {
        var proposal = JsonNode.Parse(Proposal)!;
        if (specifyHealth)
        {
            var initial = proposal["parameters"]!["Fleet.Starting"]!["initial"]!;
            initial["fighter"]!["Health"] = fighterHealth;
            initial["tanker"]!["Health"] = tankerHealth;
        }

        await using var factory = new Factory();
        using var first = Player(factory, "p1");
        using var second = Player(factory, "p2");
        await OpenLobby(first);
        var revision = await Propose(first, proposal.ToJsonString());
        await Respond(first, $"{revision}/confirm", HttpStatusCode.NoContent);
        await Respond(second, $"{revision}/confirm", HttpStatusCode.NoContent);
        await Respond(first, $"{revision}/start", HttpStatusCode.NoContent);

        await factory.Game.Enqueue(() =>
        {
            Assert.Equal(fighterHealth, Items().Get("fleet-1-1").GetProperty("Health"));
            Assert.Equal(tankerHealth, Items().Get("fleet-1-2").GetProperty("Health"));
            Assert.Equal(fighterHealth, Items().Get("fleet-2-1").GetProperty("Health"));
        }).WaitAsync(Timeout);
    }
}
