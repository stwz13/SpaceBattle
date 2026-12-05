using System.Net.Http.Json;
using App;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleFeedbackHttpTests
{
    private const string FaultingTick = "Tests.NamedTick";

    [Fact]
    public async Task Named_Actions_Handle_Orders_And_Tick_Failures_And_Can_Leave_Movement_To_The_Standard_Policy()
    {
        var tickFails = 0;
        var reaction = new NamedErrorActionProbe("observe-failure", context => context.Site != FailureSite.Movement);
        var archive = new SnapshotBattleResultStore(new MemorySnapshotStore(new()));
        await using var factory = new Factory
        {
            Archive = archive,
            RegisterErrorActions = services =>
            {
                services.AddShared<INamedErrorAction>(reaction);
                services.AddShared(new NamedErrorOptions
                {
                    Rules = [new(FailureSite.Order, typeof(InvalidCastException).FullName!, reaction.Name),
                        new(FailureSite.Movement, typeof(InvalidCastException).FullName!, reaction.Name),
                        new(FailureSite.Tick, typeof(InvalidOperationException).FullName!, reaction.Name)]
                });
                services.AddShared<IGameRuleParameter>(new GameClassParameter<bool>(FaultingTick, value => value.GetBoolean(), enabled =>
                {
                    if (!enabled) return;
                    RegisterIoCDependencyGamePlugins.AddBuiltIn(new GameMechanic(registration =>
                        registration.RegisterMacroStep(BattleMechanicDependencies.BeforeMovementMacro, "Plugins.Tests.Fault",
                            (_, _) => new CallbackCommand(() =>
                            {
                                if (Volatile.Read(ref tickFails) == 1) throw new InvalidOperationException("tick probe");
                            }))));
                }));
            }
        };
        using var first = Player(factory, "p1");
        using var second = Player(factory, "p2");
        var host = await StartWithFailingTick(factory, first, second);

        await host.Enqueue(() => Assert.Throws<ArgumentException>(() => Ioc.Resolve<NamedErrorActions>(ErrorDependencies.NamedActions, "extra")))
            .WaitAsync(Timeout);

        await host.Enqueue(() =>
            ItemsForNamedError().Get("s1").SetProperty("AngularVelocity", "invalid angle")).WaitAsync(Timeout);
        var order = await Settled(first, await Order(first, new { id = "s1", action = "Rotation" }));
        Assert.Equal(OrderExecutionStatus.Failed, order.Status);
        Assert.Equal("execution_failed", order.Reason);
        Assert.Equal(GameId, (await reaction.Observed(FailureSite.Order).WaitAsync(Timeout)).GameId);

        await host.Enqueue(() =>
        {
            var ship = ItemsForNamedError().Get("s1");
            ship.SetProperty("FuelConsumption", 1);
            ship.SetProperty("Speed", 3);
            ship.SetProperty("Position", "invalid position");
            Ioc.Resolve<LongOperationCommands>(MovementDependencies.CreateOperation, ship).Start.Execute();
        }).WaitAsync(Timeout);
        Assert.IsType<InvalidCastException>((await reaction.Observed(FailureSite.Movement).WaitAsync(Timeout)).Error);
        await host.Enqueue(() => ItemsForNamedError().Get("s1").SetProperty("Position", new Vector(0, 0))).WaitAsync(Timeout);
        Assert.Null(archive.Find(GameId));

        Volatile.Write(ref tickFails, 1);
        Assert.Equal("tick probe", (await reaction.Observed(FailureSite.Tick).WaitAsync(Timeout)).Error.Message);
        using var timeout = new CancellationTokenSource(Timeout);
        while (archive.Find(GameId) is null) await Task.Delay(10, timeout.Token);
        var outcome = archive.Find(GameId);
        Assert.True(outcome!.Failed);
        Assert.True(outcome.IsFinished);
    }

    [Fact]
    public void A_Named_Error_Catalog_Rejects_Invalid_Configuration_And_Preserves_An_Unmatched_Exception()
    {
        var action = new NamedErrorActionProbe("probe", _ => true);
        var rule = new NamedErrorRule(FailureSite.Tick, typeof(InvalidOperationException).FullName!, action.Name);
        Assert.Throws<ArgumentNullException>(() => new NamedErrorActions(null!, []));
        Assert.Throws<ArgumentNullException>(() => new NamedErrorActions([], null!));
        Assert.Throws<ArgumentException>(() => new NamedErrorActions([], [action, action]));
        Assert.Throws<ArgumentException>(() => new NamedErrorActions([rule, rule], [action]));
        Assert.Throws<ArgumentException>(() => new NamedErrorActions([rule], []));
        Assert.Throws<ArgumentException>(() => new NamedErrorActions([rule with { ExceptionType = "" }], [action]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new NamedErrorActions([rule with { Site = (FailureSite)100 }], [action]));
        Assert.Throws<ArgumentNullException>(() => new NamedErrorActionModule(new NamedErrorOptions(), []).Configure(null!));
        var catalog = new NamedErrorActions([rule], [action]);
        var original = new InvalidOperationException("no order rule");
        Assert.Same(original, Assert.Throws<InvalidOperationException>(() => catalog.Execute("match", FailureSite.Order, () => throw original)));
    }

    [Fact]
    public async Task The_Host_Binds_And_Validates_A_Named_Action_From_Server_Configuration()
    {
        var action = new NamedErrorActionProbe("configuration-probe", _ => true);
        await using var root = new WebApplicationFactory<Program>();
        await using var host = root.WithWebHostBuilder(builder => builder
            .ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Server:JwtSecret"] = AuthenticationTests.Secret,
                ["Server:ErrorActions:Rules:0:Site"] = "Tick",
                ["Server:ErrorActions:Rules:0:ExceptionType"] = "System.InvalidOperationException",
                ["Server:ErrorActions:Rules:0:Action"] = action.Name
            }))
            .ConfigureServices(services => services.AddShared<INamedErrorAction>(action)));
        using var client = host.CreateClient();
        var rule = Assert.Single(host.Services.GetRequiredService<NamedErrorOptions>().Rules);
        Assert.Equal(new NamedErrorRule(FailureSite.Tick, "System.InvalidOperationException", action.Name), rule);
    }

    private static async Task<IManagedGameHost> StartWithFailingTick(Factory factory, HttpClient first, HttpClient second)
    {
        using var lobby = await first.PostAsJsonAsync(Path + "/rules/lobby", new[] { "p1", "p2" });
        lobby.EnsureSuccessStatusCode();
        using var proposal = await first.PutAsJsonAsync(Path + "/rules", new
        {
            parameters = new Dictionary<string, bool> { [FaultingTick] = true }
        });
        proposal.EnsureSuccessStatusCode();
        foreach (var player in new[] { first, second })
        {
            using var confirm = await player.PostAsync(Path + "/rules/1/confirm", null);
            confirm.EnsureSuccessStatusCode();
        }
        using var started = await first.PostAsync(Path + "/rules/1/start", null);
        started.EnsureSuccessStatusCode();
        await Ship(first, "s1", "p1", 0);
        await Ship(second, "s2", "p2", 20);
        var runtime = factory.Services.GetRequiredService<IServerApplication>().Runtime;
        var host = Assert.IsAssignableFrom<IManagedGameHost>(runtime.Find(GameId));
        await host.Enqueue(() => { }).WaitAsync(Timeout);
        return host;
    }

    private static IGameItemStorage ItemsForNamedError() => Ioc.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage);
}
