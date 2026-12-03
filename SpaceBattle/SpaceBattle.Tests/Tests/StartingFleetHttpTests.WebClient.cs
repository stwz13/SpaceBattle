using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace SpaceBattle.Tests;

public sealed partial class StartingFleetHttpTests
{
    [Fact]
    public async Task Browser_Game_Flow_Shows_Only_Own_Receipt_And_Updated_Ship()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(14));
        await using var factory = new Factory();
        using var first = Player(factory, "p1");
        using var second = Player(factory, "p2");
        var page = await first.GetStringAsync("/play/", timeout.Token);
        Assert.Contains("./pilot-panel.mjs", page);

        await OpenLobby(first);
        var revision = await Propose(first, Proposal);
        await Respond(first, $"{revision}/confirm", HttpStatusCode.NoContent);
        await Respond(second, $"{revision}/confirm", HttpStatusCode.NoContent);
        await Respond(first, $"{revision}/start", HttpStatusCode.NoContent);

        using var accepted = await first.PostAsJsonAsync("/messages", new
        {
            gameId = GameId, command = "FleetOrder", args = new { id = "fleet-1-1", action = "Rotation" }
        }, timeout.Token);
        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        var location = Assert.IsAssignableFrom<Uri>(accepted.Headers.Location).OriginalString;
        using var otherReceipt = await second.GetAsync(location, timeout.Token);
        Assert.Equal(HttpStatusCode.NotFound, otherReceipt.StatusCode);

        while (true)
        {
            var receipt = await first.GetFromJsonAsync<JsonElement>(location, timeout.Token);
            var outcome = receipt.GetProperty("status").GetString();
            if (outcome == "Executed") break;
            Assert.Contains(outcome, new[] { "Queued", "Running" });
            await Task.Delay(30, timeout.Token);
        }

        var view = await first.GetFromJsonAsync<JsonElement>($"/games/{GameId}/state", timeout.Token);
        var ship = Assert.Single(view.GetProperty("items").EnumerateArray(), item => item.GetProperty("id").GetString() == "fleet-1-1");
        Assert.Equal(2, ship.GetProperty("direction").GetInt32());
    }
}
