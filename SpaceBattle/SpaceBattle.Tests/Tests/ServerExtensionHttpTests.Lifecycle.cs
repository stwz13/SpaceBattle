using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using App;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class ServerExtensionHttpTests
{
    private const string LifecycleRule = "Tests.Lifecycle";

    [Fact]
    public async Task Both_Kinds_Of_Rule_Roll_Back_In_One_Game_Scope_When_Activation_Fails()
    {
        var events = new ConcurrentQueue<string>();
        var fail = false;
        void Record(string step)
        {
            Assert.Equal(Match, Ioc.Resolve<IBattleContext>(BattleContextDependencies.Context).Id);
            events.Enqueue(step);
        }

        await using var factory = new Factory();
        await using var rules = LifecycleHost(factory,
            new LifecycleProbeRule(() => Record("start tick"), () => Record("stop tick")));
        await using var host = rules.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.AddSingleton<IBattleRuleFactory>(new TestBattleRuleFactory("Tests.BattleHook", _ => new BattleRuleHooks(
                Activate: _ =>
                {
                    Record("start hook");
                    if (fail) throw new InvalidOperationException("hook failed");
                },
                Suspend: () => Record("stop hook"))))));
        var game = await StartLifecycleBattle(host);
        await game.Wake().WaitAsync(Timeout);
        await game.PauseAndSnapshot().WaitAsync(Timeout);
        fail = true;
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => game.Resume().WaitAsync(Timeout));
        Assert.Equal("hook failed", error.Message);
        Assert.Equal(new[] { "start tick", "start hook", "stop hook", "stop tick",
            "start tick", "start hook", "stop hook", "stop tick" }, events);
    }

    [Fact]
    public async Task Tick_Rules_Activate_Once_And_Suspend_In_Reverse_In_Their_Game_Scope()
    {
        var events = new ConcurrentQueue<string>();
        void Record(string step)
        {
            Assert.Equal(Match, Ioc.Resolve<IBattleContext>(BattleContextDependencies.Context).Id);
            events.Enqueue(step);
        }

        await using var factory = new Factory();
        await using var host = LifecycleHost(factory,
            new LifecycleProbeRule(() => Record("start first"), () => Record("stop first")),
            new LifecycleProbeRule(() => Record("start second"), () => Record("stop second")));
        var game = await StartLifecycleBattle(host);

        await game.Wake().WaitAsync(Timeout);
        await game.PauseAndSnapshot().WaitAsync(Timeout);
        await game.Resume().WaitAsync(Timeout);
        await game.PauseAndSnapshot().WaitAsync(Timeout);

        Assert.Equal(new[] { "start first", "start second", "stop second", "stop first",
            "start first", "start second", "stop second", "stop first" }, events);
    }

    [Fact]
    public async Task Tick_Rule_Lifecycle_Cleans_Up_On_Failure_And_Allows_Another_Activation()
    {
        var errors = new ConcurrentQueue<string>();
        var activationFails = false;
        var suspensionFails = false;
        await using var factory = new Factory();
        await using var host = LifecycleHost(factory,
            new LifecycleProbeRule(() => { }, () => errors.Enqueue("first suspended")),
            new LifecycleProbeRule(() =>
            {
                if (activationFails) throw new InvalidOperationException("activation failed");
            }, () =>
            {
                if (suspensionFails) throw new InvalidOperationException("suspension failed");
            }));
        var game = await StartLifecycleBattle(host);
        await game.PauseAndSnapshot().WaitAsync(Timeout);

        activationFails = true;
        var activation = await Assert.ThrowsAsync<InvalidOperationException>(() => game.Resume().WaitAsync(Timeout));
        Assert.Equal("activation failed", activation.Message);
        suspensionFails = true;
        var cleanup = await Assert.ThrowsAsync<AggregateException>(() => game.Resume().WaitAsync(Timeout));
        Assert.Equal(new[] { "activation failed", "suspension failed" }, cleanup.InnerExceptions.Select(error => error.Message));

        activationFails = false;
        await game.Resume().WaitAsync(Timeout);
        var suspension = await Assert.ThrowsAsync<AggregateException>(() => game.PauseAndSnapshot().WaitAsync(Timeout));
        Assert.Equal("suspension failed", Assert.Single(suspension.InnerExceptions).Message);
        Assert.Equal(4, errors.Count);

        suspensionFails = false;
        await game.Resume().WaitAsync(Timeout);
        await game.PauseAndSnapshot().WaitAsync(Timeout);
        Assert.Equal(5, errors.Count);
    }

    private static WebApplicationFactory<Program> LifecycleHost(Factory host, params LifecycleProbeRule[] rules) =>
        host.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.AddSingleton<IGameRuleParameter>(new GameClassParameter<int>(LifecycleRule, value => value.GetInt32(), marker =>
            {
                foreach (var (rule, index) in rules.Select((rule, index) => (rule, index)))
                    RegisterIoCDependencyBattleTickRules.Add<LifecycleProbeRule, ProbeState>($"{LifecycleRule}.{index}",
                        (_, _) => rule, _ => new ProbeState(marker));
            }))));

    private static async Task<IManagedGameHost> StartLifecycleBattle(WebApplicationFactory<Program> host)
    {
        using var first = host.CreateClient();
        using var second = host.CreateClient();
        first.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AuthenticationTests.Token("p1", Match));
        second.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AuthenticationTests.Token("p2", Match));
        using var lobby = await first.PostAsJsonAsync(Rules + "/lobby", new[] { "p1", "p2" });
        lobby.EnsureSuccessStatusCode();
        using var proposal = await first.PutAsJsonAsync(Rules, new { parameters = new Dictionary<string, int> { [LifecycleRule] = 1 } });
        proposal.EnsureSuccessStatusCode();
        foreach (var client in new[] { first, second })
        {
            using var confirmation = await client.PostAsync(Rules + "/1/confirm", null);
            confirmation.EnsureSuccessStatusCode();
        }
        using var start = await first.PostAsync(Rules + "/1/start", null);
        start.EnsureSuccessStatusCode();
        var runtime = host.Services.GetRequiredService<IServerApplication>().Runtime;
        return Assert.IsAssignableFrom<IManagedGameHost>(runtime.Find(Match));
    }
}
