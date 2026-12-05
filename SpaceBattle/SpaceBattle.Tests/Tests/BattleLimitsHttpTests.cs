using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using App;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class BattleLimitsHttpTests
{
    private const string Match = "battle-limits";
    private const string Lobby = "/games/battle-limits/rules";
    private const string Result = "/games/battle-limits/result";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Agreed_Limits_Remove_A_Projectile_And_Draw_After_Restore_Without_Counting_Downtime(bool legacy)
    {
        var clock = new ManualTimeProvider();
        await using var source = new BattleLimitsTestHost(clock);
        using var first = Player(source, "p1");
        using var second = Player(source, "p2");
        await Start(first, second, new { battleSeconds = 20, projectileSeconds = 3 });
        await source.Game(Match).Enqueue(() =>
        {
            Tick();
            AddProjectile(new Vector(0, 1000));
            Tick();
            Assert.Contains(Items().GetSnapshot(), IsProjectile);
            clock.Advance(2_000);
        }).WaitAsync(Timeout);
        var store = new MemorySnapshotStore(new());
        await source.Runtime.SnapshotAndStop(store).WaitAsync(Timeout);
        var snapshot = JsonNode.Parse(store.Load(Match))!;
        var rule = snapshot["extensions"]!["pluginState"]!["Battle.Limits"]!;
        Assert.NotEmpty(rule.AsObject());
        if (legacy)
        {
            var extensions = snapshot["extensions"]!.AsObject();
            extensions["actionRules"]!["battleRules"] = new JsonObject
            {
                ["Battle.Limits"] = new JsonObject
                {
                    ["Elapsed"] = extensions["pluginState"]!["battleClock"]!.DeepClone(),
                    ["LaunchedAt"] = rule.DeepClone()
                }
            };
            extensions.Remove("pluginState");
            store.Save(Match, snapshot.ToJsonString());
        }

        clock.Advance(120_000);
        await using var target = new BattleLimitsTestHost(clock);
        using var player = Player(target, "p1");
        await target.Runtime.Restore(store).WaitAsync(Timeout);
        Assert.Equal(new BattleProgress(true, false, null), await player.GetFromJsonAsync<BattleProgress>(Result));
        await target.Game(Match).Enqueue(() =>
        {
            Assert.Contains(Items().GetSnapshot(), IsProjectile);
            clock.Advance(999);
            Tick();
            Assert.Contains(Items().GetSnapshot(), IsProjectile);
            clock.Advance(1);
            Tick();
            Assert.DoesNotContain(Items().GetSnapshot(), IsProjectile);
            clock.Advance(16_999);
            Tick();
            Assert.False(BattleSimulationModule.ReadProgress()!.IsFinished);
            clock.Advance(1);
            Tick();
        }).WaitAsync(Timeout);
        Assert.Equal(new BattleProgress(true, true, null), await player.GetFromJsonAsync<BattleProgress>(Result));
    }

    [Fact]
    public async Task A_Hit_On_The_Deadline_Wins_Through_The_Existing_Collision_Path()
    {
        var clock = new ManualTimeProvider();
        await using var host = new BattleLimitsTestHost(clock);
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        await Start(first, second, new { battleSeconds = 10, projectileSeconds = 3 });
        await host.Game(Match).Enqueue(() =>
        {
            Tick();
            var target = Items().GetSnapshot().Single(item => Equals(item.GetProperty("Owner"), "p2"));
            target.SetProperty("Position", new Vector(0, 0));
            target.SetProperty("Health", 1);
            var end = new Vector(10, 0);
            var projectile = AddProjectile(end);
            Ioc.Resolve<WorldMovementSegments>(WorldCollisionDependencies.MovementSegments)
                .Record(projectile, new Vector(-10, 0), end);
            clock.Advance(10_000);
            Tick();
            Assert.Equal(true, target.GetProperty("Destroyed"));
            Assert.DoesNotContain(Items().GetSnapshot(), IsProjectile);
        }).WaitAsync(Timeout);
        Assert.Equal(new BattleProgress(true, true, "p1"), await first.GetFromJsonAsync<BattleProgress>(Result));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task The_Host_Default_Is_Substitutable_Through_DI(bool withoutLimits, bool finishes)
    {
        var clock = new ManualTimeProvider();
        await using var host = new BattleLimitsTestHost(clock, withoutLimits);
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        var limits = host.Services.GetRequiredService<Func<BattleLimits?>>()();
        if (withoutLimits)
            Assert.Null(limits);
        else
            Assert.Equal(600, limits?.BattleSeconds);

        await Start(first, second);
        await host.Game(Match).Enqueue(() =>
        {
            Tick();
            Ioc.Resolve<LongOperationCommands>(MovementDependencies.CreateOperation, Ship("p1")).Start.Execute();
            clock.Advance(600_000);
            Tick();
        }).WaitAsync(Timeout);
        Assert.Equal(new BattleProgress(true, finishes, null), await first.GetFromJsonAsync<BattleProgress>(Result));
        if (finishes)
        {
            var saved = JsonNode.Parse(await host.Game(Match).PauseAndSnapshot().WaitAsync(Timeout))!;
            Assert.Empty(saved["extensions"]!["actionRules"]!["activeMovement"]!.AsArray());
        }
    }

    [Theory]
    [InlineData("null")]
    [InlineData("""{"battleSeconds":0,"projectileSeconds":3}""")]
    [InlineData("""{"battleSeconds":10,"projectileSeconds":-1}""")]
    [InlineData("""{"battleSeconds":10,"projectileSeconds":3,"typo":1}""")]
    public async Task Invalid_Limits_Are_Rejected_Before_Confirmation(string settings)
    {
        await using var host = new BattleLimitsTestHost(new ManualTimeProvider());
        using var first = Player(host, "p1");
        using var lobby = await first.PostAsJsonAsync(Lobby + "/lobby", new[] { "p1", "p2" });
        lobby.EnsureSuccessStatusCode();
        using var input = new StringContent("{\"parameters\":{\"Battle.Limits\":" + settings + "}}",
            Encoding.UTF8, "application/json");
        using var proposed = await first.PutAsync(Lobby, input);
        Assert.Equal(HttpStatusCode.BadRequest, proposed.StatusCode);
    }

    private static async Task Start(HttpClient first, HttpClient second, object? limits = null)
    {
        using var lobby = await first.PostAsJsonAsync(Lobby + "/lobby", new[] { "p1", "p2" });
        lobby.EnsureSuccessStatusCode();
        var parameters = new Dictionary<string, object>
        {
            ["Fleet.Starting"] = new { fleets = new { p1 = new[] { "fighter" }, p2 = new[] { "fighter" } } }
        };
        if (limits is not null)
            parameters.Add("Battle.Limits", limits);
        using var proposal = await first.PutAsJsonAsync(Lobby, new { parameters });
        proposal.EnsureSuccessStatusCode();
        using var confirmFirst = await first.PostAsync(Lobby + "/1/confirm", null);
        using var confirmSecond = await second.PostAsync(Lobby + "/1/confirm", null);
        confirmFirst.EnsureSuccessStatusCode();
        confirmSecond.EnsureSuccessStatusCode();
        using var started = await first.PostAsync(Lobby + "/1/start", null);
        Assert.True(started.IsSuccessStatusCode, await started.Content.ReadAsStringAsync());
    }

    private static HttpClient Player(BattleLimitsTestHost host, string player)
    {
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AuthenticationTests.Token(player, Match));
        return client;
    }

    private static IGameItemStorage Items() => Ioc.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage);
    private static IGameItem Ship(string owner) => Items().GetSnapshot().Single(item => Equals(item.GetProperty("Owner"), owner));
    private static bool IsProjectile(IGameItem item) => Equals(item.GetProperty("Kind"), "Projectile");
    private static void Tick() => Ioc.Resolve<Lib.ICommand>(GameTickDependencies.Step).Execute();

    private static IGameItem AddProjectile(Vector position)
    {
        var factory = Ioc.Resolve<IProjectileFactory>(ShootingDependencies.Factory, Ship("p1"));
        var item = factory.Create(position, new Angle(0), 3, 1);
        Items().Add((string)item.GetProperty("Id"), item);
        return item;
    }
}
