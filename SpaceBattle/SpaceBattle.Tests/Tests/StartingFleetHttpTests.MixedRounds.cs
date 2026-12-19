using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class StartingFleetHttpTests
{
    [Fact]
    public async Task Round_is_unavailable_for_missing_games_and_games_without_round_orders()
    {
        await using var factory = SessionFactory(new RoundPhysicsLanguage());
        using var player = Player(factory, "p1");
        using var missing = await player.GetAsync($"/games/{GameId}/round");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        var host = factory.ServerApplication.Runtime.Start(GameId);
        using var unsupported = await player.GetAsync($"/games/{GameId}/round");
        Assert.Equal(HttpStatusCode.NotFound, unsupported.StatusCode);

        using (host.Game.Scope.Enter())
            RuntimeFixture.Register(GameProjections.State.Key, _ => (Func<PlayerIdentity, JsonObject?>)(_ => null));
        using var absent = await player.GetAsync($"/games/{GameId}/state");
        Assert.Equal(HttpStatusCode.NotFound, absent.StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Human_And_Bot_Share_One_Fleet_Order_Round(bool humanFirst)
    {
        var bots = new RoundPhysicsLanguage();
        await using var factory = SessionFactory(bots, "00:00:15");
        using var human = Player(factory, "p1");
        using var bot = Player(factory, "p2");
        await OpenLobby(human);
        using var source = new StringContent("frozen", Encoding.UTF8, "text/plain");
        using var uploaded = await bot.PutAsync("/players/me/program/session-test", source);
        Assert.Equal(HttpStatusCode.NoContent, uploaded.StatusCode);
        var installed = await bot.GetFromJsonAsync<JsonObject>("/players/me/program");
        Assert.Equal("session-test", installed!["language"]!.GetValue<string>());
        var rules = JsonNode.Parse(ProgramBattle)!;
        rules["parameters"]!["Programs.Sources"] = new JsonObject { ["p1"] = "human", ["p2"] = "bot" };
        var revision = await Agree(human, bot, rules.ToJsonString());
        await Respond(human, $"{revision}/start", HttpStatusCode.NoContent);

        using var deadline = new CancellationTokenSource(Timeout);
        using var anonymous = factory.CreateClient();
        using var noIdentity = await anonymous.GetAsync($"/games/{GameId}/round");
        Assert.Equal(HttpStatusCode.Unauthorized, noIdentity.StatusCode);
        using var noProgram = await anonymous.GetAsync("/players/me/program");
        Assert.Equal(HttpStatusCode.Unauthorized, noProgram.StatusCode);
        using var wrongGame = await human.GetAsync("/games/another/round");
        Assert.Equal(HttpStatusCode.Forbidden, wrongGame.StatusCode);
        using var botView = await bot.GetAsync($"/games/{GameId}/round");
        Assert.Equal(HttpStatusCode.Forbidden, botView.StatusCode);
        var reply = await bots.NextReply(deadline.Token);
        var round = await Round(human, deadline.Token);
        using var impostor = await Order(bot, "fleet-2-1", round);
        Assert.Equal(HttpStatusCode.Forbidden, impostor.StatusCode);
        await RejectInvalidRoundMessages(human, round);

        if (humanFirst)
        {
            using var accepted = await Order(human, "fleet-1-1", round);
            Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
            using var duplicate = await Order(human, "fleet-1-1", round);
            Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        }
        else reply.SetResult("""{"id":"fleet-2-1","action":"Movement"}""");

        await factory.Game.Execute(() =>
        {
            Assert.Equal(new Vector(0, 0), Items().Get("fleet-1-1").GetProperty("Position"));
            Assert.Equal(new Vector(20, 0), Items().Get("fleet-2-1").GetProperty("Position"));
        }).WaitAsync(deadline.Token);

        if (humanFirst) reply.SetResult("""{"id":"fleet-2-1","action":"Movement"}""");
        else
        {
            using var accepted = await Order(human, "fleet-1-1", round);
            Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        }

        reply = await bots.NextReply(deadline.Token);
        using var stale = await Order(human, "fleet-1-1", round);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        var next = await Round(human, deadline.Token);
        Assert.NotEqual(round, next);
        await factory.Game.Execute(() =>
        {
            Assert.Equal(new Vector(1, 0), Items().Get("fleet-1-1").GetProperty("Position"));
            Assert.Equal(new Vector(19, 0), Items().Get("fleet-2-1").GetProperty("Position"));
        }).WaitAsync(deadline.Token);

        using var rejectedAtExecution = await Order(human, "fleet-2-1", next);
        Assert.Equal(HttpStatusCode.Accepted, rejectedAtExecution.StatusCode);
        reply.SetResult("null");
        _ = await bots.NextReply(deadline.Token);
        await factory.Game.Execute(() =>
            Assert.Equal(new Vector(19, 0), Items().Get("fleet-2-1").GetProperty("Position"))).WaitAsync(deadline.Token);
        var interrupted = await Round(human, deadline.Token);
        var snapshot = JsonNode.Parse(await factory.Game.PauseAndSnapshot().WaitAsync(deadline.Token))!;
        var programs = snapshot["extensions"]!["pluginState"]!["Programs.Automatic"]!.AsObject();
        Assert.Equal("p2", Assert.Single(programs).Key);
        var pausedRound = await human.GetFromJsonAsync<JsonObject>($"/games/{GameId}/round");
        Assert.True(pausedRound!.ContainsKey("round"));
        Assert.Null(pausedRound["round"]);
        using var paused = await Order(human, "fleet-1-1", interrupted);
        Assert.Equal(HttpStatusCode.Conflict, paused.StatusCode);
        await factory.Game.Resume().WaitAsync(deadline.Token);
        Assert.NotEqual(interrupted, await Round(human, deadline.Token));
    }

    private static async Task RejectInvalidRoundMessages(HttpClient human, Guid round)
    {
        using var otherGame = await human.PostAsJsonAsync("/messages", new
        {
            gameId = "another-game",
            command = "FleetOrder",
            args = new { round }
        });
        Assert.Equal(HttpStatusCode.Forbidden, otherGame.StatusCode);

        using var otherCommand = await human.PostAsJsonAsync("/messages", new
        {
            gameId = GameId,
            command = "Movement",
            args = new { round }
        });
        Assert.Equal(HttpStatusCode.BadRequest, otherCommand.StatusCode);

        object[] invalidArgs =
        [
            Array.Empty<object>(),
            new { id = "fleet-1-1" },
            new { round = 1 },
            new { round = "invalid-guid" },
            new { round }
        ];
        foreach (var args in invalidArgs)
        {
            using var invalid = await human.PostAsJsonAsync("/messages", new
            {
                gameId = GameId,
                command = "FleetOrder",
                args
            });
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }
    }

    private static Task<HttpResponseMessage> Order(HttpClient player, string ship, Guid round) =>
        player.PostAsJsonAsync("/messages", new
        {
            gameId = GameId,
            command = "FleetOrder",
            args = new { id = ship, action = "Movement", round }
        });

    private static async Task<Guid> Round(HttpClient player, CancellationToken token)
    {
        do
        {
            var reply = await player.GetFromJsonAsync<JsonObject>($"/games/{GameId}/round", token);
            if (reply?["round"]?.GetValue<Guid>() is { } id) return id;
            await Task.Delay(20, token);
        } while (true);
    }
}
