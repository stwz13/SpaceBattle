using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class BattleMechanicTests
{
    private const string Match = "battle-rule-hooks";
    private const string Probe = "test.counter";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Registered_Rule_Restores_Its_State_And_Publishes_A_Draw()
    {
        var moved = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var suspended = 0;
        var sourceRule = new GameMechanic(registration =>
        {
            var steps = 0;
            registration.RegisterLifecycle(_ => new Lifecycle(() => { }, () => Interlocked.Increment(ref suspended)));
            registration.RegisterMacroStep(BattleMechanicDependencies.BeforeMovementMacro, "Plugins.Tests.Counter",
                (_, args) => new CallbackCommand(() =>
                {
                    if (((IReadOnlyCollection<IGameItem>)args[0]).Count != 2) return;
                    steps++;
                    moved.TrySetResult();
                }));
            registration.RegisterSnapshotSection(Probe, _ => JsonValue.Create(steps), (_, data) => steps = data.GetValue<int>());
        });
        await using var source = Host(sourceRule);
        await Start(source);
        await moved.Task.WaitAsync(Timeout);
        var store = new MemorySnapshotStore(new());
        await Runtime(source).SnapshotAndStop(store).WaitAsync(Timeout);
        var saved = JsonNode.Parse(store.Load(Match))!;
        var savedSteps = saved["extensions"]!["pluginState"]![Probe]!.GetValue<int>();
        Assert.True(savedSteps > 0);
        Assert.Equal(1, Volatile.Read(ref suspended));

        await using var noRule = Host();
        await Assert.ThrowsAsync<FormatException>(() => Runtime(noRule).Restore(store).WaitAsync(Timeout));

        var activated = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var targetRule = new GameMechanic(registration =>
        {
            var steps = 0;
            registration.RegisterSnapshotSection(Probe, _ => null, (_, data) => steps = data.GetValue<int>());
            registration.RegisterLifecycle(_ => new Lifecycle(() => activated.TrySetResult(steps), () => { }));
            registration.RegisterMacroStep(BattleMechanicDependencies.ResolveDrawMacro, "Plugins.Tests.Draw",
                (services, _) => services.Resolve<ICommand>(BattleMechanicDependencies.Draw));
        });
        await using var target = Host(targetRule);
        using var player = Player(target, "p1");
        await Runtime(target).Restore(store).WaitAsync(Timeout);
        Assert.Equal(savedSteps, await activated.Task.WaitAsync(Timeout));

        using var until = new CancellationTokenSource(Timeout);
        BattleProgress? result;
        do
        {
            result = await player.GetFromJsonAsync<BattleProgress>($"/games/{Match}/result", until.Token);
            if (result?.IsFinished != true)
                await Task.Delay(10, until.Token);
        } while (result?.IsFinished != true);
        Assert.Equal(new BattleProgress(true, true, null), result);
    }

    [Fact]
    public async Task A_Battle_Snapshot_With_Malformed_Rule_State_Is_Rejected()
    {
        await using var host = Host();
        using var player = Player(host, "p1");
        var store = new MemorySnapshotStore(new());
        store.Save(Match, """
            {"gameId":"battle-rule-hooks","items":[],"commands":[],"extensions":{"actionRules":{
              "actions":{},"parameters":{},"fleetParticipants":["p1","p2"],"battleRules":5
            }}}
            """);
        await Assert.ThrowsAsync<FormatException>(() => Runtime(host).Restore(store).WaitAsync(Timeout));
    }

    private static WebApplicationFactory<Program> Host(params IGamePlugin[] rules) =>
        new ItemKindDefinitionTestHost(null).WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            foreach (var rule in rules)
                services.AddShared(rule);
        }));

    private static IGameRuntime Runtime(WebApplicationFactory<Program> host) =>
        host.Services.GetRequiredService<IServerApplication>().Runtime;

    private sealed class Lifecycle(Action activate, Action suspend) : IGameMechanicLifecycle
    {
        public void Activate() => activate();
        public void Suspend() => suspend();
    }

    private static HttpClient Player(WebApplicationFactory<Program> host, string player)
    {
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AuthenticationTests.Token(player, Match));
        return client;
    }

    private static async Task Start(WebApplicationFactory<Program> host)
    {
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        var path = $"/games/{Match}/rules";
        using var created = await first.PostAsJsonAsync(path + "/lobby", new[] { "p1", "p2" });
        created.EnsureSuccessStatusCode();
        using var proposed = await first.PutAsJsonAsync(path, new
        {
            parameters = new Dictionary<string, object>
            {
                ["Fleet.Starting"] = new { fleets = new { p1 = new[] { "fighter" }, p2 = new[] { "fighter" } } }
            }
        });
        proposed.EnsureSuccessStatusCode();
        using var approvedByFirst = await first.PostAsync(path + "/1/confirm", null);
        using var approvedBySecond = await second.PostAsync(path + "/1/confirm", null);
        approvedByFirst.EnsureSuccessStatusCode();
        approvedBySecond.EnsureSuccessStatusCode();
        using var started = await first.PostAsync(path + "/1/start", null);
        Assert.True(started.IsSuccessStatusCode, await started.Content.ReadAsStringAsync());
    }
}
