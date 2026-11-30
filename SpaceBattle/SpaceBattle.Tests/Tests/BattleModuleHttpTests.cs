using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using App;
using App.Scopes;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class BattleModuleHttpTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Agreed_Battles_Run_Independent_Module_Hooks_On_Their_Game_Threads()
    {
        var events = new ConcurrentQueue<(string Game, string Event)>();
        var firstFrame = new TaskCompletionSource<WorldCollisionFrame>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondFrame = new TaskCompletionSource<WorldCollisionFrame>(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstModule = new BattleModuleTestAdapter(context =>
        {
            var name = context.Battle.Id;
            if (!context.Parameters["Probe.Enabled"].GetBoolean()) return new BattleModuleHooks();

            var phases = new List<string>();
            var firstTick = true;
            return new BattleModuleHooks
            {
                Lifecycle = new BattleModuleLifecycle(new CallbackCommand(() =>
                {
                    Assert.Same(context.Battle, Ioc.Resolve<IBattleContext>(BattleContextDependencies.Context));
                    events.Enqueue((name, "activate"));
                }), new CallbackCommand(() =>
                {
                    Assert.Same(context.Battle, Ioc.Resolve<IBattleContext>(BattleContextDependencies.Context));
                    events.Enqueue((name, "suspend"));
                })),
                BeforeCollisions = _ => new CallbackCommand(() =>
                {
                    phases.Add("before");
                    context.RecordMovement(context.Battle.Storage.Get("p1"), new Vector(0, 0), new Vector(1, 0));
                }),
                Collisions = frame => new CallbackCommand(() =>
                {
                    phases.Add("collide");
                    Assert.True(frame.TryGetMovement(context.Battle.Storage.Get("p1"), out _));
                    firstFrame.TrySetResult(frame);
                }),
                AfterCollisions = _ => new CallbackCommand(() =>
                {
                    phases.Add("after");
                    Assert.Equal(new[] { "before", "collide", "after" }, phases);
                    phases.Clear();
                    if (!firstTick) return;
                    firstTick = false;
                    events.Enqueue((name, "tick"));
                })
            };
        });
        var secondModule = new CollisionProbeBattleModule(secondFrame);
        await using var host = new BattleModuleTestHost(firstModule, secondModule);
        await StartAndPopulate(host, "with-module", true);
        await StartAndPopulate(host, "without-module", false);

        var game = host.Game("with-module");
        await game.Wake().WaitAsync(Timeout);
        Assert.Same(await firstFrame.Task.WaitAsync(Timeout), await secondFrame.Task.WaitAsync(Timeout));
        await game.PauseAndSnapshot().WaitAsync(Timeout);
        await game.Resume().WaitAsync(Timeout);
        await game.PauseAndSnapshot().WaitAsync(Timeout);

        Assert.Equal(new[] { "activate", "tick", "suspend", "activate", "suspend" },
            events.Select(entry => entry.Event));
        Assert.All(events, entry => Assert.Equal("with-module", entry.Game));
    }

    [Fact]
    public void Battle_Module_Registration_Validates_The_Installation_Contract()
    {
        Assert.Throws<ArgumentNullException>(() => new RegisterIoCDependencyBattleModules(null!));
        var command = new CallbackCommand(() => { });
        Assert.Throws<ArgumentNullException>(() => new BattleModuleLifecycle(null!, command));
        Assert.Throws<ArgumentNullException>(() => new BattleModuleLifecycle(command, null!));
        Assert.Throws<ArgumentNullException>(() => new BattleSimulationModule(
            new BattleShipKindClassifier(["Ship"]), new SegmentProjectileCollisionDetector(), null!));

        new InitCommand().Execute();
        using var entered = new GameScope(Ioc.Resolve<object>("IoC.Scope.Create")).Enter();
        new RegisterIoCDependencyBattleModules([]).Execute();
        Assert.Throws<ArgumentException>(() => Ioc.Resolve<BattleModuleHooks[]>(BattleModuleDependencies.Install, "invalid"));
    }

    private static async Task StartAndPopulate(BattleModuleTestHost host, string game, bool enabled)
    {
        using var first = Player(host, game, "p1");
        using var second = Player(host, game, "p2");
        var path = $"/games/{game}/rules";
        using var lobby = await first.PostAsJsonAsync(path + "/lobby", new[] { "p1", "p2" });
        lobby.EnsureSuccessStatusCode();
        using var proposal = await first.PutAsJsonAsync(path, new
        {
            actions = new Dictionary<string, string[]>(),
            parameters = new Dictionary<string, bool> { ["Probe.Enabled"] = enabled }
        });
        proposal.EnsureSuccessStatusCode();
        using var firstApproval = await first.PostAsync(path + "/1/confirm", null);
        firstApproval.EnsureSuccessStatusCode();
        using var secondApproval = await second.PostAsync(path + "/1/confirm", null);
        secondApproval.EnsureSuccessStatusCode();
        using var start = await first.PostAsync(path + "/1/start", null);
        start.EnsureSuccessStatusCode();
        await CreateShip(first, game, "p1");
        await CreateShip(second, game, "p2");
        await host.Game(game).Enqueue(() => { }).WaitAsync(Timeout);
    }

    private static async Task CreateShip(HttpClient client, string game, string owner)
    {
        using var response = await client.PostAsJsonAsync("/messages", new
        {
            gameId = game,
            command = "CreateItem",
            args = new
            {
                id = owner,
                kind = "Ship",
                properties = new Dictionary<string, object> { ["Owner"] = new { type = "string", value = owner } }
            }
        });
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    private static HttpClient Player(BattleModuleTestHost host, string game, string id)
    {
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AuthenticationTests.Token(id, game));
        return client;
    }
}
