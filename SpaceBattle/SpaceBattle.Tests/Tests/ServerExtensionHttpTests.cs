using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class ServerExtensionHttpTests
{
    private const string Match = "extension-match";
    private const string Closed = "closed-game-id";
    private const string Rules = "/games/" + Match + "/rules";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_Registered_Rule_Runs_All_Tick_Phases_And_Restores_Its_State(bool withoutLimits)
    {
        await using var first = new Factory(withoutLimits);
        using var one = Player(first, "p1");
        using var two = Player(first, "p2");
        await Start(one, two);
        await Ship(one, "s1", "p1");
        await Ship(two, "s2", "p2");
        await first.Extension.PhasesReady.Task.WaitAsync(Timeout);

        var snapshot = await first.Host.PauseAndSnapshot().WaitAsync(Timeout);
        using var json = JsonDocument.Parse(snapshot);
        var actionRules = json.RootElement.GetProperty("extensions").GetProperty("actionRules");
        var state = actionRules.GetProperty("tickRules");
        Assert.Equal(18, state.GetProperty("Tests.TickProbe").GetProperty("Marker").GetInt32());
        Assert.Equal(withoutLimits, actionRules.TryGetProperty("tickRuleElapsed", out _));
        Assert.Equal(!withoutLimits, actionRules.TryGetProperty("battleRules", out _));
        var ships = json.RootElement.GetProperty("items");
        Assert.All(ships.EnumerateArray(), ship => Assert.Equal(3, ship.GetProperty("properties").GetProperty("Speed").GetProperty("value").GetInt32()));

        await using var next = new Factory(withoutLimits);
        using var restored = Player(next, "p1");
        var storage = new MemorySnapshotStore(new());
        storage.Save(Closed, "invalid snapshot for a denied game ID");
        storage.Save(Match, snapshot);
        await next.Runtime.Restore(storage).WaitAsync(Timeout);
        await next.Extension.PhasesReady.Task.WaitAsync(Timeout);
        Assert.Equal(18, next.Extension.RestoredMarker);
        Assert.DoesNotContain(next.Runtime.Games, game => game.Id == Closed);
    }

    [Fact]
    public async Task Registered_Http_And_Runtime_Policies_Preserve_Authentication_And_Isolate_Tick_Failure()
    {
        await using var factory = new Factory();
        using var one = Player(factory, "p1");
        using var two = Player(factory, "p2");
        Assert.Throws<InvalidOperationException>(() => factory.Runtime.Start(Closed));
        Assert.True(factory.Extension.Installed);
        using var extraRoute = await one.GetAsync("/extension-probe");
        Assert.Equal(HttpStatusCode.NoContent, extraRoute.StatusCode);
        using var proposal = await one.PostAsJsonAsync($"/games/{Closed}/rules/lobby", new[] { "p1", "p2" });
        Assert.Equal(HttpStatusCode.Forbidden, proposal.StatusCode);
        using var denied = Player(factory, "p1", Closed);
        using var deniedLobby = await denied.PostAsJsonAsync($"/games/{Closed}/rules/lobby", new[] { "p1", "p2" });
        Assert.Equal(HttpStatusCode.Conflict, deniedLobby.StatusCode);

        using var anonymous = factory.CreateClient();
        using var unauthorized = await anonymous.PostAsync($"/games/{Match}/program/run", null);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        using var run = await one.PostAsync($"/games/{Match}/program/run", null);
        Assert.Equal(HttpStatusCode.NoContent, run.StatusCode);
        await Start(one, two);
        await Ship(one, "s1", "p1");
        await Ship(two, "s2", "p2");
        await factory.Extension.PhasesReady.Task.WaitAsync(Timeout);
        factory.Extension.FaultNextTick();
        var outcome = await factory.Extension.Finished.Task.WaitAsync(Timeout);
        Assert.True(outcome.Failed);
        Assert.True(outcome.IsFinished);
        using var result = await one.GetAsync($"/games/{Match}/result");
        Assert.Equal(HttpStatusCode.Accepted, result.StatusCode);
        Assert.Equal(outcome, await result.Content.ReadFromJsonAsync<BattleOutcome>());
        Assert.Equal(Match, await factory.Extension.Released.Task.WaitAsync(Timeout));
        Assert.True(factory.Extension.Received >= 2);
        Assert.True(factory.Extension.Recovered >= 2);

        var snapshot = await factory.Host.PauseAndSnapshot().WaitAsync(Timeout);
        await using var restored = new Factory();
        using var client = Player(restored, "p1");
        var snapshots = new MemorySnapshotStore(new());
        snapshots.Save(Match, snapshot);
        await restored.Runtime.Restore(snapshots).WaitAsync(Timeout);
        Assert.True((await restored.Extension.Finished.Task.WaitAsync(Timeout)).Failed);
        Assert.Equal(outcome, await client.GetFromJsonAsync<BattleOutcome>($"/games/{Match}/result"));
    }

    private static async Task Start(HttpClient first, HttpClient second)
    {
        using var lobby = await first.PostAsJsonAsync(Rules + "/lobby", new[] { "p1", "p2" });
        lobby.EnsureSuccessStatusCode();
        using var proposal = await first.PutAsJsonAsync(Rules, new { parameters = new Dictionary<string, int> { ["Tests.TickProbe"] = 17 } });
        proposal.EnsureSuccessStatusCode();
        foreach (var client in new[] { first, second })
        {
            using var confirmation = await client.PostAsync(Rules + "/1/confirm", null);
            confirmation.EnsureSuccessStatusCode();
        }
        using var start = await first.PostAsync(Rules + "/1/start", null);
        start.EnsureSuccessStatusCode();
    }

    private static async Task Ship(HttpClient client, string id, string owner)
    {
        using var reply = await client.PostAsJsonAsync("/messages", new
        {
            gameId = Match, command = "CreateItem", args = new
            {
                id, kind = "Ship", properties = new Dictionary<string, object>
                {
                    ["Owner"] = new { type = "string", value = owner },
                    ["Position"] = new { type = "vector", value = new[] { 0, 0 } },
                    ["Speed"] = new { type = "int", value = 3 },
                }
            }
        });
        Assert.Equal(HttpStatusCode.Accepted, reply.StatusCode);
    }

    private static HttpClient Player(Factory factory, string player, string game = Match)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AuthenticationTests.Token(player, game));
        return client;
    }
}
