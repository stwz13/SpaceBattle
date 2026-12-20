using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleFeedbackHttpTests
{
    private const string GameId = "feedback-match";
    private const string Path = "/games/" + GameId;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Order_Receipt_Is_Not_Found_When_Storage_Is_Disabled()
    {
        await using var factory = new Factory { EnableReceipts = false };
        using var player = Player(factory, "p1");

        using var response = await player.GetAsync($"{Path}/orders/{Guid.NewGuid():D}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task A_Queued_Order_Updates_Its_Owners_Receipt_And_The_Public_State()
    {
        await using var factory = new Factory();
        using var first = Player(factory, "p1");
        using var second = Player(factory, "p2");
        using var wrongGame = Player(factory, "p1", "other");
        using var anonymous = factory.CreateClient();
        var host = await Start(factory, first, second);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        var blocked = host.Execute(() => { entered.SetResult(); release.Wait(Timeout); });
        await entered.Task.WaitAsync(Timeout);
        string location;
        try
        {
            location = await Order(first, new { id = "s1", action = "Rotation" });
            var queued = await first.GetFromJsonAsync<OrderReceipt>(location);
            Assert.Equal(OrderExecutionStatus.Queued, queued!.Status);
            using var otherPlayer = await second.GetAsync(location);
            using var otherGame = await wrongGame.GetAsync(location);
            using var noToken = await anonymous.GetAsync(location);
            Assert.Equal(HttpStatusCode.NotFound, otherPlayer.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, otherGame.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, noToken.StatusCode);
        }
        finally { release.Set(); }
        await blocked.WaitAsync(Timeout);
        Assert.Equal(OrderExecutionStatus.Executed, (await Settled(first, location)).Status);

        var snapshot = await second.GetFromJsonAsync<JsonElement>(Path + "/state");
        Assert.False(snapshot.GetProperty("archived").GetBoolean());
        var ships = snapshot.GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal(new[] { "s1", "s2" }, ships.Select(ship => ship.GetProperty("id").GetString()));
        Assert.Equal("Ship", ships[0].GetProperty("kind").GetString());
        Assert.Equal("p1", ships[0].GetProperty("owner").GetString());
        Assert.Equal(0, ships[0].GetProperty("position")[0].GetInt32());
        Assert.Equal(1, ships[0].GetProperty("direction").GetInt32());
        Assert.False(ships[0].TryGetProperty("fuel", out _));
        Assert.False(ships[0].TryGetProperty("ammo", out _));
        using var privateState = await wrongGame.GetAsync(Path + "/state");
        using var anonymousState = await anonymous.GetAsync(Path + "/state");
        Assert.Equal(HttpStatusCode.Forbidden, privateState.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousState.StatusCode);
    }

    [Fact]
    public async Task Rejected_And_Failed_Orders_Report_Stable_Reason_Codes()
    {
        await using var factory = new Factory();
        using var first = Player(factory, "p1");
        using var second = Player(factory, "p2");
        var host = await Start(factory, first, second);
        var wrongOwner = await Settled(first, await Order(first, new { id = "s2", action = "Rotation" }));
        Assert.Equal(OrderExecutionStatus.Rejected, wrongOwner.Status);
        Assert.Equal("forbidden", wrongOwner.Reason);
        var invalid = await Settled(first, await Order(first, new { id = "s1", action = "" }));
        Assert.Equal(OrderExecutionStatus.Rejected, invalid.Status);
        Assert.Equal("invalid_order", invalid.Reason);

        await host.Execute(() => App.Ioc.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage)
            .Get("s1").SetProperty("AngularVelocity", "bad runtime property")).WaitAsync(Timeout);
        var failed = await Settled(first, await Order(first, new { id = "s1", action = "Rotation" }));
        Assert.Equal(OrderExecutionStatus.Failed, failed.Status);
        Assert.Equal("execution_failed", failed.Reason);
    }

    [Fact]
    public async Task Player_Programs_Return_The_Same_Order_Location()
    {
        await using var factory = new Factory();
        using var first = Player(factory, "p1");
        using var second = Player(factory, "p2");
        await Start(factory, first, second);
        using var upload = await first.PutAsync("/players/me/program/test-language", new StringContent("rotate"));
        Assert.Equal(HttpStatusCode.NoContent, upload.StatusCode);
        using var run = await first.PostAsync(Path + "/program/run", null);
        var location = await ReadLocation(run);
        Assert.Equal(OrderExecutionStatus.Executed, (await Settled(first, location)).Status);
    }

    [Fact]
    public async Task A_Suspended_Observer_Can_Retry_And_An_Archived_Observer_Gets_The_Result()
    {
        var archive = new SnapshotBattleResultStore(new MemorySnapshotStore(new()));
        var final = new BattleOutcome(true, true, "p1");
        archive.Save("archived", final);
        await using var factory = new Factory { Archive = archive };
        using var first = Player(factory, "p1");
        using var second = Player(factory, "p2");
        using var spectator = Player(factory, "p1", "archived");
        using var unknown = Player(factory, "p1", "unknown");
        var host = await Start(factory, first, second);
        await host.Execute(() => host.Game.Paused = true).WaitAsync(Timeout);
        var location = await Order(first, new { id = "s1", action = "Rotation" });
        await host.Execute(() => Assert.NotEmpty(host.Game.Pending)).WaitAsync(Timeout);
        var serialized = await host.PauseAndSnapshot().WaitAsync(Timeout);
        var queued = await first.GetFromJsonAsync<OrderReceipt>(location);
        Assert.Contains(queued!.OrderId.ToString(), serialized, StringComparison.Ordinal);
        try
        {
            using var suspended = await first.GetAsync(Path + "/state");
            Assert.Equal(HttpStatusCode.ServiceUnavailable, suspended.StatusCode);
        }
        finally { await host.Resume().WaitAsync(Timeout); }
        Assert.Equal(OrderExecutionStatus.Executed, (await Settled(first, location)).Status);
        var closed = await spectator.GetFromJsonAsync<BattleObservation>("/games/archived/state");
        Assert.True(closed!.Archived);
        Assert.Empty(closed.Items);
        Assert.Equal(final, closed.Progress);
        using var missing = await unknown.GetAsync("/games/unknown/state");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        var saved = new MemorySnapshotStore(new());
        saved.Save(GameId, serialized);
        await using var target = new Factory();
        using var restored = Player(target, "p1");
        var runtime = target.Services.GetRequiredService<IServerApplication>().Runtime;
        await runtime.Restore(saved).WaitAsync(Timeout);
        var restoredHost = Assert.IsAssignableFrom<IManagedGameHost>(runtime.Find(GameId));
        await restoredHost.Enqueue(() => { }).WaitAsync(Timeout);
        var afterRestart = await restored.GetFromJsonAsync<BattleObservation>(Path + "/state");
        Assert.Equal(1, afterRestart!.Items.Single(item => item.Id == "s1").Direction);
        using var oldReceipt = await restored.GetAsync(location);
        Assert.Equal(HttpStatusCode.NotFound, oldReceipt.StatusCode);
    }

    private static async Task<IManagedGameHost> Start(Factory factory, HttpClient first, HttpClient second, object? rules = null)
    {
        using var lobby = await first.PostAsJsonAsync(Path + "/rules/lobby", new[] { "p1", "p2" });
        lobby.EnsureSuccessStatusCode();
        using var proposal = await first.PutAsJsonAsync(Path + "/rules", CurrentBattleTestConfiguration.Rules(rules));
        proposal.EnsureSuccessStatusCode();
        foreach (var client in new[] { first, second })
        {
            using var confirm = await client.PostAsync(Path + "/rules/1/confirm", null);
            confirm.EnsureSuccessStatusCode();
        }
        using var start = await first.PostAsync(Path + "/rules/1/start", null);
        start.EnsureSuccessStatusCode();
        await Ship(first, "s1", "p1", 0);
        await Ship(second, "s2", "p2", 20);
        var game = Assert.IsAssignableFrom<IManagedGameHost>(factory.Services.GetRequiredService<IServerApplication>().Runtime.Find(GameId));
        await game.Enqueue(() => { }).WaitAsync(Timeout);
        return game;
    }

    private static async Task Ship(HttpClient client, string id, string owner, int x)
    {
        using var response = await client.PostAsJsonAsync("/messages", new
        {
            gameId = GameId, command = "CreateItem", args = new
            {
                id, kind = "Ship", properties = new Dictionary<string, object>
                {
                    ["Owner"] = new { type = "string", value = owner },
                    ["Position"] = new { type = "vector", value = new[] { x, 0 } },
                    ["Direction"] = new { type = "angle", value = 0 },
                    ["AngularVelocity"] = new { type = "angle", value = 1 },
                    ["Fuel"] = new { type = "int", value = 5 },
                    ["Ammo"] = new { type = "int", value = 2 },
                    ["Speed"] = new { type = "int", value = 1 },
                },
            },
        });
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    private static async Task<string> Order(HttpClient client, object args)
    {
        using var response = await client.PostAsJsonAsync("/messages", new { gameId = GameId, command = FleetOrderCommand.Name, args });
        return await ReadLocation(response);
    }

    private static async Task<string> ReadLocation(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = body.GetProperty("orderId").GetGuid();
        var location = Assert.IsType<Uri>(response.Headers.Location).OriginalString;
        Assert.Equal($"{Path}/orders/{id:D}", location);
        return location;
    }

    private static async Task<OrderReceipt> Settled(HttpClient client, string location)
    {
        using var deadline = new CancellationTokenSource(Timeout);
        while (true)
        {
            var receipt = Assert.IsType<OrderReceipt>(await client.GetFromJsonAsync<OrderReceipt>(location, deadline.Token));
            if (receipt.Status is not (OrderExecutionStatus.Queued or OrderExecutionStatus.Running)) return receipt;
            await Task.Delay(10, deadline.Token);
        }
    }

    private static HttpClient Player(Factory factory, string id, string game = GameId)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AuthenticationTests.Token(id, game));
        return client;
    }
}
