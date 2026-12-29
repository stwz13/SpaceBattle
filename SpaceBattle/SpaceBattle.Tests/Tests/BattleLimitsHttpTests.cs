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

    [Fact]
    public async Task Agreed_Limits_Remove_A_Projectile_And_Draw_After_Restore_Without_Counting_Downtime()
    {
        var clock = new ManualTimeProvider();
        await using var source = new BattleLimitsTestHost(clock);
        using var first = Player(source, "p1");
        using var second = Player(source, "p2");
        await Start(first, second, new { battleRounds = 20, projectileRounds = 3 });
        await source.Game(Match).Enqueue(() =>
        {
            Tick();
            AddProjectile(new Vector(0, 1000));
            Tick();
            Assert.Contains(Items().GetSnapshot(), IsProjectile);
            Tick();
        }).WaitAsync(Timeout);
        var store = new MemorySnapshotStore(new());
        await source.Runtime.SnapshotAndStop(store).WaitAsync(Timeout);
        var snapshot = JsonNode.Parse(store.Load(Match))!;
        var rule = snapshot["extensions"]!["pluginState"]!["Battle.Limits"]!;
        Assert.NotEmpty(rule.AsObject());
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
            CurrentBattleTestConfiguration.AdvanceRounds(14);
            Assert.False(App.Ioc.Resolve<Func<BattleProgress?>>(BattleServices.CurrentProgress.Key)()!.IsFinished);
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
        await Start(first, second, new { battleRounds = 10, projectileRounds = 3 });
        await host.Game(Match).Enqueue(() =>
        {
            Tick();
            var target = Items().GetSnapshot().Single(item => Equals(item.GetProperty("Owner"), "p2"));
            target.SetProperty("Position", new Vector(0, 0));
            target.SetProperty("Health", 1);
            var end = new Vector(10, 0);
            var projectile = AddProjectile(end);
            Ioc.Resolve<global::Platform.Runtime.ICommand>(MovementDependencies.RecordPath, projectile, new MovementSegment(new Vector(-10, 0), end)).Execute();
            CurrentBattleTestConfiguration.AdvanceRounds(8);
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
        await using var host = new BattleLimitsTestHost(clock);
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        await Start(first, second, withoutLimits: withoutLimits);
        await host.Game(Match).Enqueue(() =>
        {
            Tick();
            Ioc.Resolve<global::Platform.Runtime.ICommand>(MovementDependencies.Start, Ship("p1")).Execute();
            CurrentBattleTestConfiguration.AdvanceRounds(598);
            Tick();
        }).WaitAsync(Timeout);
        Assert.Equal(new BattleProgress(true, finishes, null), await first.GetFromJsonAsync<BattleProgress>(Result));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("""{"battleRounds":0,"projectileRounds":3}""")]
    [InlineData("""{"battleRounds":10,"projectileRounds":-1}""")]
    [InlineData("""{"battleRounds":10,"projectileRounds":3,"typo":1}""")]
    public async Task Invalid_Limits_Are_Rejected_Before_Confirmation(string settings)
    {
        await using var host = new BattleLimitsTestHost(new ManualTimeProvider());
        using var first = Player(host, "p1");
        using var lobby = await first.PostAsJsonAsync(Lobby + "/lobby", new[] { "p1", "p2" });
        lobby.EnsureSuccessStatusCode();
        using var input = new StringContent(CurrentBattleTestConfiguration.Rules(JsonNode.Parse("{\"parameters\":{\"Battle.Limits\":" + settings + "}}")).ToJsonString(),
            Encoding.UTF8, "application/json");
        using var proposed = await first.PutAsync(Lobby, input);
        Assert.Equal(HttpStatusCode.BadRequest, proposed.StatusCode);
    }

    private static async Task Start(HttpClient first, HttpClient second, object? limits = null, bool withoutLimits = false)
    {
        using var lobby = await first.PostAsJsonAsync(Lobby + "/lobby", new[] { "p1", "p2" });
        lobby.EnsureSuccessStatusCode();
        var parameters = new Dictionary<string, object>
        {
            ["Fleet.Starting"] = new { fleets = new { p1 = new[] { "fighter" }, p2 = new[] { "fighter" } } }
        };
        if (limits is not null)
            parameters.Add("Battle.Limits", limits);
        using var proposal = await first.PutAsJsonAsync(Lobby, CurrentBattleTestConfiguration.Rules(new { parameters }, withoutLimits: withoutLimits));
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
    private static void Tick() => CurrentBattleTestConfiguration.AdvanceRounds(1);

    private static IGameItem AddProjectile(Vector position)
    {
        var factory = Ioc.Resolve<IProjectileFactory>(ShootingDependencies.Factory, Ship("p1"));
        var item = factory.Create(position, new Angle(0), 3, 1);
        Items().Add((string)item.GetProperty("Id"), item);
        return item;
    }
}
