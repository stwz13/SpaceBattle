using System.Net;
using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class MeteorFieldHttpTests
{
    private const string Package = "meteors@1";
    private const string OperatorToken = "test-catalog-operator";
    private static readonly string Dll = System.IO.Path.Combine(AppContext.BaseDirectory, "MeteorsPlugin.dll");
    private const string GameId = "meteor-match";
    private const string Rules = "/games/" + GameId + "/rules";
    private const string State = "/games/" + GameId + "/state";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Another_Registered_Tick_Rule_Runs_Alongside_Meteors_And_Saves_Its_Own_State()
    {
        var phases = new ConcurrentDictionary<string, bool>();
        await using var factory = new Factory(new TestClock()) { ObservePhase = name => phases.TryAdd(name, true) };
        using var first = Player(factory, "p1");
        using var second = Player(factory, "p2");
        await Publish(factory);
        await Start(first, second, maxActive: 1, includeProbe: true);
        await Ship(first, "s1", "p1", 0, 10);
        await Ship(second, "s2", "p2", 0, 20);
        await Eventually(() => Task.FromResult(phases.ContainsKey("prepare") && phases.ContainsKey("collide") && phases.ContainsKey("complete")));
        var host = Assert.IsAssignableFrom<IManagedGameHost>(factory.Runtime.Find(GameId));
        var snapshot = await host.PauseAndSnapshot().WaitAsync(Timeout);
        using var json = System.Text.Json.JsonDocument.Parse(snapshot);
        var rules = json.RootElement.GetProperty("extensions").GetProperty("pluginState");
        Assert.Equal(17, rules.GetProperty("Tests.TickRule").GetProperty("Marker").GetInt32());
        Assert.True(rules.TryGetProperty("Battle.Meteors", out _));
    }

    [Fact]
    public async Task A_Full_Field_Skips_Spawns_And_The_Next_Slot_Survives_Restore()
    {
        var clock = new TestClock();
        await using var source = new Factory(clock);
        using var first = Player(source, "p1");
        using var second = Player(source, "p2");
        await Publish(source);
        await Start(first, second, maxActive: 1);
        clock.Advance(10);
        Assert.Empty(await Meteors(first));
        using var manualMeteor = await first.PostAsJsonAsync("/messages", new
        {
            gameId = GameId, command = "CreateItem", args = new
            {
                id = "manual-meteor", kind = "Meteor", properties = new Dictionary<string, object>
                {
                    ["Owner"] = new { type = "string", value = "p1" },
                },
            },
        });
        Assert.Equal(HttpStatusCode.Accepted, manualMeteor.StatusCode);
        await Ship(first, "s1", "p1", 0, 10);
        await Ship(second, "s2", "p2", 0, 20);
        await Eventually(async () => (await Observe(first)).Progress?.HasStarted == true);
        Assert.Empty(await Meteors(first));

        clock.Advance(2);
        await Eventually(async () => (await Meteors(first)).Length == 1);
        var meteor = Assert.Single(await Meteors(first));
        Assert.Equal(new[] { -4, 0 }, meteor.Position);
        Assert.Null(meteor.Owner);
        var sourceGame = Assert.IsAssignableFrom<IManagedGameHost>(source.Runtime.Find(GameId));
        await sourceGame.PauseAndSnapshot().WaitAsync(Timeout);
        clock.Advance(100);
        await sourceGame.Resume().WaitAsync(Timeout);
        Assert.Equal(meteor.Position, Assert.Single(await Meteors(first)).Position);
        clock.Advance(2);
        await Eventually(async () => (await Meteors(first)).Single().Position![0] == 0);
        Assert.Equal(meteor.Id, Assert.Single(await Meteors(first)).Id);
        clock.Advance(1);
        await Eventually(async () => (await Meteors(first)).Single().Position![0] == 2);

        var store = new MemorySnapshotStore(new());
        await source.Runtime.SnapshotAndStop(store).WaitAsync(Timeout);
        clock.Advance(100);
        await using var target = new Factory(clock, source.PluginStorage);
        using var resumed = Player(target, "p1");
        await target.Runtime.Restore(store).WaitAsync(Timeout);
        var restored = Assert.Single(await Meteors(resumed));
        Assert.Equal(meteor.Id, restored.Id);
        Assert.Equal(new[] { 2, 0 }, restored.Position);

        clock.Advance(1);
        await Eventually(async () => (await Meteors(resumed)).Length == 0);
        clock.Advance(1);
        var game = Assert.IsAssignableFrom<IManagedGameHost>(target.Runtime.Find(GameId));
        await game.Enqueue(() => { }).WaitAsync(Timeout);
        Assert.Empty(await Meteors(resumed));
        clock.Advance(1);
        await Eventually(async () => (await Meteors(resumed)).Length == 1);
        var next = Assert.Single(await Meteors(resumed));
        Assert.NotEqual(meteor.Id, next.Id);
        Assert.Equal(new[] { 4, 1 }, next.Position);
        Assert.Equal(Angle.Denominator / 2, next.Direction);
    }

    [Fact]
    public async Task A_Swept_Meteor_Impact_Disables_The_Ship_And_Ends_The_Battle()
    {
        var clock = new TestClock();
        await using var factory = new Factory(clock);
        using var first = Player(factory, "p1");
        using var second = Player(factory, "p2");
        await Publish(factory);
        await Start(first, second, maxActive: 2);
        await Ship(first, "s1", "p1", 0, 10);
        await Ship(second, "s2", "p2", 0, 0);
        await Eventually(async () => (await Observe(first)).Progress?.HasStarted == true);
        clock.Advance(2);
        await Eventually(async () => (await Meteors(first)).Length == 1);
        clock.Advance(4);
        await Eventually(async () => (await Observe(first)).Progress == new BattleOutcome(true, true, "p1"));
        var state = await Observe(first);
        Assert.True(state.Items.Single(item => item.Id == "s2").Destroyed);
        Assert.False(state.Items.Single(item => item.Id == "s1").Destroyed);
        Assert.DoesNotContain(state.Items, item => item.Kind == "Meteor" && item.Position![1] == 0);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{\"intervalSeconds\":0,\"speed\":2,\"maxActive\":1}")]
    [InlineData("{\"intervalSeconds\":2,\"speed\":-1,\"maxActive\":1}")]
    [InlineData("{\"intervalSeconds\":2,\"speed\":2,\"maxActive\":0}")]
    [InlineData("{\"intervalSeconds\":2,\"speed\":2,\"maxActive\":3}")]
    public async Task Meteor_Settings_Must_Satisfy_The_Server_Limit(string settings)
    {
        await using var factory = new Factory(new TestClock());
        using var first = Player(factory, "p1");
        await Lobby(first);
        await Publish(factory);
        using var body = new StringContent("{\"plugins\":[\"meteors@1\"],\"parameters\":{\"Battle.Meteors\":" + settings + "}}", Encoding.UTF8, "application/json");
        using var reply = await first.PutAsync(Rules, body);
        Assert.Equal(HttpStatusCode.BadRequest, reply.StatusCode);
    }

    [Fact]
    public async Task Invalid_Field_Bounds_Prevent_Publication()
    {
        await using var factory = new Factory(new TestClock(), fieldSettings: """{"LeftX":5,"RightX":1,"MaxActive":2}""");
        using var reply = await Upload(factory);
        Assert.Equal(HttpStatusCode.BadRequest, reply.StatusCode);
    }

    private static async Task Publish(Factory factory)
    {
        using var reply = await Upload(factory);
        Assert.True(reply.StatusCode == HttpStatusCode.Created, await reply.Content.ReadAsStringAsync());
    }

    private static async Task<HttpResponseMessage> Upload(Factory factory)
    {
        using var admin = factory.CreateClient();
        admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", OperatorToken);
        using var body = new ByteArrayContent(await File.ReadAllBytesAsync(Dll));
        body.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return await admin.PutAsync($"/rule-library/plugins/{Package}", body);
    }

    private static async Task Start(HttpClient first, HttpClient second, int maxActive, bool includeProbe = false)
    {
        await Lobby(first);
        var parameters = new Dictionary<string, object> { ["Battle.Meteors"] = new { intervalSeconds = 2, speed = 2, maxActive } };
        if (includeProbe) parameters.Add("Tests.TickRule", 17);
        using var proposal = await first.PutAsJsonAsync(Rules, new { plugins = new[] { Package },
            actions = new Dictionary<string, string[]> { ["Rotation"] = ["Commands.SpaceBattle_Lib_RotateCommand", "Commands.SpaceBattle_Lib_RotateCommand"] },
            availableActions = new[] { "Rotation" }, parameters });
        proposal.EnsureSuccessStatusCode();
        foreach (var player in new[] { first, second })
        {
            using var confirm = await player.PostAsync(Rules + "/1/confirm", null);
            confirm.EnsureSuccessStatusCode();
        }
        using var start = await first.PostAsync(Rules + "/1/start", null);
        start.EnsureSuccessStatusCode();
    }

    private static async Task Lobby(HttpClient first)
    {
        using var lobby = await first.PostAsJsonAsync(Rules + "/lobby", new[] { "p1", "p2" });
        lobby.EnsureSuccessStatusCode();
    }

    private static async Task Ship(HttpClient client, string id, string owner, int x, int y)
    {
        using var response = await client.PostAsJsonAsync("/messages", new
        {
            gameId = GameId, command = "CreateItem", args = new
            {
                id, kind = "Ship", properties = new Dictionary<string, object>
                {
                    ["Owner"] = new { type = "string", value = owner },
                    ["Position"] = new { type = "vector", value = new[] { x, y } },
                    ["Direction"] = new { type = "angle", value = 0 },
                    ["AngularVelocity"] = new { type = "angle", value = 1 },
                },
            },
        });
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    private static async Task<BattleObservation> Observe(HttpClient client) =>
        (await client.GetFromJsonAsync<BattleObservation>(State))!;

    private static async Task<BattleObservedItem[]> Meteors(HttpClient client) =>
        (await Observe(client)).Items.Where(item => item.Kind == "Meteor").ToArray();

    private static async Task Eventually(Func<Task<bool>> check)
    {
        using var deadline = new CancellationTokenSource(Timeout);
        while (!await check()) await Task.Delay(10, deadline.Token);
    }

    private static HttpClient Player(Factory factory, string id)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AuthenticationTests.Token(id, GameId));
        return client;
    }
}
