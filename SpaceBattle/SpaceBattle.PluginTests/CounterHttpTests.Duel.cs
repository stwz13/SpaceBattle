using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using SpaceBattle.Lib;

namespace SpaceBattle.PluginTests;

public sealed partial class CounterHttpTests
{
    [Fact]
    public async Task Isolated_moves_private_views_and_result_survive_recovery()
    {
        var storage = Path.Combine(AppContext.BaseDirectory, "duel", Guid.NewGuid().ToString("N"));
        var store = new MemorySnapshotStore(new());
        const string rules = "/games/count/rules";
        const string result = "/games/count/result";
        const string state = "/games/count/state";
        async Task Bid(Factory host, HttpClient client, string id, int amount)
        {
            await Succeeds(client.PostAsJsonAsync("/messages", new { gameId = "count", command = "Bid", args = new { id, amount } }));
            await host.App.Runtime.Games.Single(g => g.Id == "count").Enqueue(() => { }).WaitAsync(Timeout);
        }

        await using (var source = new Factory(storage, "empty"))
        {
            using var admin = source.CreateClient();
            admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Factory.OperatorToken);
            using var binary = new ByteArrayContent(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "TestPlugins", "DuelProbe.dll")));
            await Succeeds(admin.PutAsync("/rule-library/plugins/duel", binary));
            using var alice = source.ClientFor("alice");
            using var bob = source.ClientFor("bob");
            await Succeeds(alice.PostAsJsonAsync(rules + "/lobby", new[] { "alice", "bob" }));
            await Succeeds(alice.PutAsJsonAsync(rules, new { actions = new { }, plugins = new[] { "duel" } }));
            await Succeeds(alice.PostAsync(rules + "/1/confirm", null));
            await Succeeds(bob.PostAsync(rules + "/1/confirm", null));
            await Succeeds(alice.PostAsync(rules + "/1/start", null));
            await Bid(source, alice, "seat1", 1);
            await Bid(source, bob, "seat2", 5);
            Assert.Equal(HttpStatusCode.NotFound, (await alice.GetAsync(result)).StatusCode);
            Assert.Equal(1, (await alice.GetFromJsonAsync<JsonObject>(state))!["points"]!.GetValue<int>());
            Assert.Equal(0, (await bob.GetFromJsonAsync<JsonObject>(state))!["points"]!.GetValue<int>());
            await Bid(source, bob, "seat2", 2);
            Assert.Equal("bob", (await alice.GetFromJsonAsync<JsonObject>(result))!["player"]!.GetValue<string>());
            await source.App.Runtime.SnapshotAndStop(store).WaitAsync(Timeout);
        }
        await using var target = new Factory(storage, "other");
        using var player = target.ClientFor("alice");
        await target.App.Runtime.Restore(store).WaitAsync(Timeout);
        await Bid(target, player, "seat1", 1);
        Assert.Equal(1, (await player.GetFromJsonAsync<JsonObject>(state))!["points"]!.GetValue<int>());
        Assert.Equal("bob", (await player.GetFromJsonAsync<JsonObject>(result))!["player"]!.GetValue<string>());
    }
}
