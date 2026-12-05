using System.Text.Json.Nodes;
using App;
using SpaceBattle.Lib;
using Command = SpaceBattle.Lib.ICommand;

namespace SpaceBattle.Tests;

public sealed class GamePluginRuntimeTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private const string Phase = "Plugins.Counter.Increment";
    private static readonly GamePluginService<Counter> State = GamePluginService<Counter>.Declare("Plugins.Counter.State");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Mechanics_Without_Battle_Modules_Restore_A_Staged_Replacement_And_Keep_Their_State(bool useLibrary)
    {
        var counter = GamePluginPackage.Prepare("counter", [new CounterPlugin(useLibrary)]);
        var replacement = GamePluginPackage.Prepare("replacement", [new ReplacementPlugin(useLibrary)]);
        var store = new MemorySnapshotStore(new());
        await using var source = new RuntimeFixture(1);
        var library = Configure(source, counter, replacement);
        var game = source.Runtime.Start("game");
        var other = source.Runtime.Start("other");
        await game.Enqueue(() =>
        {
            RegisterIoCDependencyGamePlugins.Activate(counter);
            Tick();
            if (useLibrary)
            {
                var rules = new GameActionRules(new Dictionary<string, string[]>(),
                    plugins: [counter.Name, replacement.Name], availableActions: []);
                RegisterIoCDependencyGamePlugins.Apply(library.Prepare(rules), running: true);
            }
            else
                RegisterIoCDependencyGamePlugins.Activate(replacement);
            Assert.Equal(1, ReadCounter().Value);
        }).WaitAsync(Timeout);
        await other.Enqueue(() =>
        {
            RegisterIoCDependencyGamePlugins.Activate(counter);
            Assert.Equal(0, ReadCounter().Value);
        }).WaitAsync(Timeout);
        var snapshots = await source.Runtime.SnapshotAndStop(store).WaitAsync(Timeout);
        var extensions = JsonNode.Parse(snapshots["game"])!["extensions"]!;
        Assert.Equal("counter", extensions["gamePlugins"]![0]!.GetValue<string>());
        var pending = extensions["pendingGamePlugins"]!;
        Assert.Equal("replacement", (useLibrary ? pending["packages"] : pending)![1]!.GetValue<string>());
        Assert.Equal(1, extensions["pluginState"]!["counter"]!.GetValue<int>());
        var reordered = JsonNode.Parse(snapshots["game"])!.AsObject();
        reordered["extensions"] = new JsonObject(extensions.AsObject().Reverse()
            .Select(section => KeyValuePair.Create(section.Key, section.Value?.DeepClone())));
        store.Save("game", reordered.ToJsonString());

        await using var target = new RuntimeFixture(1);
        Configure(target, counter, replacement);
        await target.Runtime.Restore(store).WaitAsync(Timeout);
        var restored = Assert.IsAssignableFrom<IManagedGameHost>(target.Runtime.Find("game"));
        await restored.Enqueue(() =>
        {
            var state = ReadCounter();
            Assert.Equal(1, state.Value);
            Tick();
            Assert.Equal(2, state.Value);
            Assert.Same(state, ReadCounter());
            Tick();
            Assert.Equal(12, state.Value);
        }).WaitAsync(Timeout);
    }

    [Fact]
    public async Task Rejected_Registrations_And_A_Failed_Tick_Preserve_The_Active_Mechanic()
    {
        await using var source = new RuntimeFixture(1);
        var counter = GamePluginPackage.Prepare("counter", [new CounterPlugin()]);
        var replacement = GamePluginPackage.Prepare("replacement", [new ReplacementPlugin()]);
        var duplicate = GamePluginPackage.Prepare("duplicate", [new CounterPlugin()]);
        var invalid = GamePluginPackage.Prepare("invalid", [new BadPhasePlugin()]);
        var conflicting = GamePluginPackage.Prepare("conflicting", [new ConflictingKeysPlugin()]);
        Configure(source, counter, replacement);
        var game = source.Runtime.Start("game");
        await game.Enqueue(() =>
        {
            RegisterIoCDependencyGamePlugins.Activate(counter);
            Assert.Throws<InvalidOperationException>(() => RegisterIoCDependencyGamePlugins.Activate(duplicate));
            Assert.Throws<InvalidOperationException>(() => RegisterIoCDependencyGamePlugins.Activate(invalid));
            Assert.Throws<InvalidOperationException>(() => RegisterIoCDependencyGamePlugins.Activate(conflicting));
            var state = ReadCounter();
            state.FailNextStep = true;
            RegisterIoCDependencyGamePlugins.Activate(replacement);
            Assert.Throws<InvalidOperationException>(Tick);
            Assert.Equal(0, state.Value);
            Tick();
            Assert.Equal(1, state.Value);
            Tick();
            Assert.Equal(11, state.Value);
        }).WaitAsync(Timeout);
    }

    private static GameRuleLibrary Configure(RuntimeFixture fixture, GamePluginPackage counter, GamePluginPackage replacement)
    {
        using var scope = fixture.Scope.Enter();
        new RegisterIoCDependencyMacroCommand().Execute();
        var packages = new[] { counter, replacement }.ToDictionary(package => package.Name, StringComparer.Ordinal);
        var library = new GameRuleLibrary(new TestCatalog(packages), []);
        RegisterIoCDependencyGamePlugins.RegisterRestore(name => packages[name], library.Prepare);
        return library;
    }

    [Fact]
    public async Task Hot_Lifecycle_Replacement_Waits_For_The_Tick_And_Restarts_The_Previous_Mechanic_On_Failure()
    {
        await using var fixture = new RuntimeFixture(1);
        using (fixture.Scope.Enter()) new RegisterIoCDependencyMacroCommand().Execute();
        var host = fixture.Runtime.Start("game");
        var events = new List<string>();
        var fail = true;
        GamePluginPackage Package(string version, bool staged) => GamePluginPackage.Prepare("mechanic", [
            new GameMechanic(registration =>
            {
                if (staged) registration.ActivateAfterTick();
                registration.RegisterLifecycle(_ => new Lifecycle(() =>
                {
                    events.Add("start " + version);
                    if (staged && fail) throw new InvalidOperationException("start failed");
                }, () => events.Add("stop " + version)));
            })
        ]);
        await host.Enqueue(() =>
        {
            RegisterIoCDependencyGamePlugins.Activate(Package("old", false));
            RegisterIoCDependencyGamePlugins.Activate(Package("new", true));
            Assert.Equal(["start old"], events);
            Assert.Equal("start failed", Assert.Throws<InvalidOperationException>(Tick).Message);
            Assert.Equal(["start old", "stop old", "start new", "stop new", "start old"], events);
            fail = false;
            Tick();
            Assert.Equal(["stop old", "start new"], events.TakeLast(2));
        }).WaitAsync(Timeout);
        await host.PauseAndSnapshot().WaitAsync(Timeout);
        Assert.Equal("stop new", events[^1]);
    }

    [Fact]
    public async Task A_Generated_Command_Can_Write_A_Property_In_A_Game_Without_Stock_Adapters()
    {
        const string key = "Plugins.Generated.Increment";
        await using var fixture = new RuntimeFixture(1);
        var package = GamePluginPackage.Prepare("generated", [
            new GameMechanic(registration => registration.RegisterGeneratedCommand<IncrementGeneratedCommand>(key))
        ]);
        var game = fixture.Runtime.Start("game");
        await game.Enqueue(() =>
        {
            RegisterIoCDependencyGamePlugins.Activate(package);
            var item = new TestGameItem();
            item.SetProperty("Count", 4);
            Ioc.Resolve<Command>(key, item).Execute();
            Assert.Equal(5, item.GetProperty("Count"));
        }).WaitAsync(Timeout);
    }

    public interface IGeneratedCounter
    {
        int Count { get; set; }
    }

    public sealed class IncrementGeneratedCommand(IGeneratedCounter counter) : Command
    {
        public void Execute() => counter.Count++;
    }

    private sealed class Lifecycle(Action activate, Action suspend) : IGameMechanicLifecycle
    {
        public void Activate() => activate();
        public void Suspend() => suspend();
    }

    private static void Tick() => Ioc.Resolve<Command>(GameTickDependencies.Step).Execute();
    private static Counter ReadCounter() => Ioc.Resolve<Counter>(State.Key);

    private sealed class Counter
    {
        public int Value { get; set; }
        public bool FailNextStep { get; set; }

        public void Increment()
        {
            if (FailNextStep)
            {
                FailNextStep = false;
                throw new InvalidOperationException("The phase failed.");
            }
            Value++;
        }
    }

    private sealed class TestCatalog(Dictionary<string, GamePluginPackage> packages) : IGamePluginCatalog
    {
        public IReadOnlyList<string> Names => packages.Keys.ToArray();
        public GamePluginPackage Load(string name) => packages[name];
    }

    private sealed class CounterPlugin(bool useLibrary = false) : IGamePlugin
    {
        public void Configure(IGamePluginRegistration registration)
        {
            registration.RegisterService(State, _ => new Counter());
            registration.RegisterCommand(Phase, (services, args) =>
            {
                Assert.Empty(args);
                return new CallbackCommand(() =>
                {
                    if (useLibrary)
                        RegisterIoCDependencyGamePlugins.ExecutePhase("Plugins.Counter.BeforeIncrement");
                    services.Resolve<Counter>(State.Key).Increment();
                });
            });
            registration.SetTickPhases(Phase);
            registration.RegisterSnapshotSection("counter", services => JsonValue.Create(services.Resolve<Counter>(State.Key).Value),
                (services, data) => services.Resolve<Counter>(State.Key).Value = data.GetValue<int>());
        }
    }

    private sealed class ReplacementPlugin(bool useLibrary = false) : IGamePlugin
    {
        public void Configure(IGamePluginRegistration registration)
        {
            registration.ActivateAfterTick();
            var phase = useLibrary ? "Plugins.Counter.ReplaceIncrement" : Phase;
            if (useLibrary)
                registration.RegisterPhaseCommand("Plugins.Counter.BeforeIncrement", phase,
                    (services, _) => new CallbackCommand(() => services.Resolve<Counter>(State.Key).Value += 9));
            else
                registration.RegisterCommand(phase,
                    (services, _) => new CallbackCommand(() => services.Resolve<Counter>(State.Key).Value += 10));
        }
    }

    private sealed class BadPhasePlugin : IGamePlugin
    {
        public void Configure(IGamePluginRegistration registration) => registration.SetTickPhases(State.Key);
    }

    private sealed class ConflictingKeysPlugin : IGamePlugin
    {
        public void Configure(IGamePluginRegistration registration) =>
            registration.RegisterCommand(State.Key, (_, _) => new EmptyCommand());
    }
}
