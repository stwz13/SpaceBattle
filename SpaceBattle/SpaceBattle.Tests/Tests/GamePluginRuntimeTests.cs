using System.Text.Json;
using System.Text.Json.Nodes;
using App;
using SpaceBattle.Lib;
using Command = Platform.Runtime.ICommand;

namespace SpaceBattle.Tests;

public sealed class GamePluginRuntimeTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private const string Phase = "Plugins.Counter.Increment";
    private static readonly GamePluginMacro Increment = new(Phase);
    private static readonly GamePluginService<Counter> State = GamePluginService<Counter>.Declare("Plugins.Counter.State");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Mechanics_Without_Battle_Modules_Restore_A_Staged_Extension_And_Keep_Their_State(bool useLibrary)
    {
        var counter = GamePluginPackage.Prepare("counter", [new CounterPlugin()]);
        var replacement = GamePluginPackage.Prepare("replacement", [new IncrementExtension()]);
        var store = new MemorySnapshotStore(new());
        await using var source = new RuntimeFixture(1);
        var library = Configure(source, counter, replacement);
        var game = source.Runtime.Start("game");
        var other = source.Runtime.Start("other");
        await game.Enqueue(() =>
        {
            InstallCounter(library, counter);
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
            InstallCounter(library, counter);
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
    public async Task Plugin_Restore_Rejects_Malformed_Package_Selections_And_Missing_Rule_Library()
    {
        await using var target = new RuntimeFixture(1);
        var counter = GamePluginPackage.Prepare("counter", [new CounterPlugin()]);
        using (target.Scope.Enter()) RegisterIoCDependencyGamePlugins.RegisterRestore(_ => counter);
        var game = target.Runtime.Start("game");
        await game.Enqueue(() =>
        {
            const string active = "Serialization.RestoreExtension.gamePlugins";
            var malformed = new JsonNode[]
            {
                new JsonArray(" "),
                new JsonArray("counter", "counter"),
                new JsonArray()
            };
            foreach (var selection in malformed)
            {
                var invalid = Assert.Throws<FormatException>(() => Ioc.Resolve<Command>(active, selection).Execute());
                Assert.Contains("Invalid game plugin package list", invalid.Message);
            }

            var pending = new JsonObject
            {
                ["packages"] = new JsonArray(),
                ["plan"] = new JsonObject { ["actions"] = new JsonObject() }
            };
            const string staged = "Serialization.RestoreExtension.pendingGamePlugins";
            Assert.Throws<FormatException>(() => Ioc.Resolve<Command>(staged, new JsonObject()).Execute());
            var noLibrary = Assert.Throws<FormatException>(() => Ioc.Resolve<Command>(staged, pending).Execute());
            Assert.Contains("No rule library", noLibrary.Message);
            Assert.Empty(RegisterIoCDependencyGamePlugins.ReadConfiguration().Packages);
        }).WaitAsync(Timeout);
    }

    [Fact]
    public async Task Reapplying_The_Same_Package_Leaves_The_Active_Mechanic_In_Place()
    {
        await using var source = new RuntimeFixture(1);
        var counter = GamePluginPackage.Prepare("counter", [new CounterPlugin()]);
        var replacement = GamePluginPackage.Prepare("replacement", [new IncrementExtension()]);
        var library = Configure(source, counter, replacement);
        var game = source.Runtime.Start("game");
        await game.Enqueue(() =>
        {
            InstallCounter(library, counter);
            Tick();
            var state = ReadCounter();

            RegisterIoCDependencyGamePlugins.Activate(counter);

            Assert.Same(state, ReadCounter());
            Assert.Equal(1, state.Value);
            Assert.Equal(counter.Name,
                Assert.Single(RegisterIoCDependencyGamePlugins.ReadConfiguration().Packages));
        }).WaitAsync(Timeout);
    }

    [Fact]
    public async Task Live_Rule_Changes_Cannot_Remove_Packages_Or_Change_Parameter_Keys_Or_Values()
    {
        await using var source = new RuntimeFixture(1);
        var counter = GamePluginPackage.Prepare("counter", [new CounterPlugin()]);
        var replacement = GamePluginPackage.Prepare("replacement", [new IncrementExtension()]);
        var library = Configure(source, counter, replacement);
        var game = source.Runtime.Start("game");
        await game.Enqueue(() =>
        {
            GameRulePlan Plan(string[] packages, params (string Name, int Value)[] parameters) =>
                library.Prepare(new GameActionRules(new Dictionary<string, string[]>(),
                    parameters.ToDictionary(pair => pair.Name, pair => JsonSerializer.SerializeToElement(pair.Value)),
                    plugins: packages));

            var start = Plan([counter.Name], ("limit", 5));
            RegisterIoCDependencyGamePlugins.Apply(start, running: false);

            var removal = Assert.Throws<InvalidOperationException>(() =>
                RegisterIoCDependencyGamePlugins.Apply(Plan([]), running: true));
            Assert.Contains("cannot be removed", removal.Message);

            var rename = Assert.Throws<InvalidOperationException>(() =>
                RegisterIoCDependencyGamePlugins.Apply(Plan([counter.Name], ("other", 5)), running: true));
            Assert.Contains("parameters", rename.Message);

            var edit = Assert.Throws<InvalidOperationException>(() =>
                RegisterIoCDependencyGamePlugins.Apply(Plan([counter.Name], ("limit", 8)), running: true));
            Assert.Contains("parameters", edit.Message);

            var addition = Assert.Throws<InvalidOperationException>(() =>
                RegisterIoCDependencyGamePlugins.Apply(Plan([counter.Name], ("limit", 5), ("other", 8)), running: true));
            Assert.Contains("parameters", addition.Message);

            Assert.Same(start.Rules, RegisterIoCDependencyGamePlugins.ReadConfiguration().Rules);
            var same = Plan([counter.Name], ("limit", 5));
            RegisterIoCDependencyGamePlugins.Apply(same, running: true);
            Assert.Same(same.Rules, RegisterIoCDependencyGamePlugins.ReadConfiguration().Rules);
        }).WaitAsync(Timeout);
    }

    [Fact]
    public async Task Rejected_Registrations_And_A_Failed_Tick_Preserve_The_Active_Mechanic()
    {
        await using var source = new RuntimeFixture(1);
        var counter = GamePluginPackage.Prepare("counter", [new CounterPlugin()]);
        var replacement = GamePluginPackage.Prepare("replacement", [new IncrementExtension()]);
        var duplicate = GamePluginPackage.Prepare("duplicate", [new CounterPlugin()]);
        var invalid = GamePluginPackage.Prepare("invalid", [new BadPhasePlugin()]);
        var conflicting = GamePluginPackage.Prepare("conflicting", [new ConflictingKeysPlugin()]);
        var library = Configure(source, counter, replacement);
        var game = source.Runtime.Start("game");
        await game.Enqueue(() =>
        {
            InstallCounter(library, counter);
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

    [Theory]
    [InlineData("Plugins.Missing", null)]
    [InlineData(null, "Plugins.Missing")]
    [InlineData("Plugins.Counter.Step", "Plugins.Counter.Step")]
    public async Task Invalid_step_order_preserves_the_active_macro(string? after, string? before)
    {
        await using var runtime = new RuntimeFixture(1);
        var counter = GamePluginPackage.Prepare("counter", [new CounterPlugin()]);
        var invalid = GamePluginPackage.Prepare("invalid", [new GameMechanic(registration =>
            registration.RegisterMacroStep(Increment, "Plugins.Tests.Ordered", (_, _) => new CallbackCommand(() => { }),
                after, before))]);
        var library = Configure(runtime, counter, invalid);
        var game = runtime.Runtime.Start("game");
        await game.Enqueue(() =>
        {
            InstallCounter(library, counter);
            Assert.Throws<InvalidOperationException>(() => RegisterIoCDependencyGamePlugins.Activate(invalid));
            Tick();
            Assert.Equal(1, ReadCounter().Value);
        }).WaitAsync(Timeout);
    }

    [Fact]
    public async Task Game_rejects_direct_action_installation_and_wrong_macro_argument_count()
    {
        await using var runtime = new RuntimeFixture(1);
        var actions = GamePluginPackage.Prepare("action", [new GameMechanic(registration =>
            registration.RegisterAction(new GamePluginAction("move", ["step"], ["step"])))]);
        var counter = GamePluginPackage.Prepare("counter", [new CounterPlugin()]);
        var library = Configure(runtime, counter, actions);
        await runtime.Runtime.Start("game").Enqueue(() =>
        {
            InstallCounter(library, counter);
            Assert.Throws<InvalidOperationException>(() => RegisterIoCDependencyGamePlugins.Activate(actions));
            Assert.Throws<ArgumentException>(() => RegisterIoCDependencyGamePlugins.ExecuteMacro(Increment, 1));
            Assert.Equal(0, ReadCounter().Value);
        }).WaitAsync(Timeout);
    }

    [Fact]
    public async Task Null_service_factory_result_is_rejected_at_resolution()
    {
        var key = GamePluginService<string>.Declare("Plugins.Tests.Missing");
        var package = GamePluginPackage.Prepare("missing", [new GameMechanic(registration =>
            registration.RegisterService(key, _ => null!))]);
        await using var runtime = new RuntimeFixture(1);
        var game = runtime.Runtime.Start("game");
        await game.Enqueue(() => RegisterIoCDependencyGamePlugins.Activate(package)).WaitAsync(Timeout);
        await game.Enqueue(() =>
        {
            var failure = Assert.Throws<InvalidOperationException>(() => Ioc.Resolve<string>(key.Key));
            Assert.Contains(key.Key, failure.Message);
        }).WaitAsync(Timeout);
    }

    private static void InstallCounter(GameRuleLibrary library, GamePluginPackage counter) =>
        RegisterIoCDependencyGamePlugins.Apply(library.Prepare(
            new GameActionRules(new Dictionary<string, string[]>(), plugins: [counter.Name])), running: false);

    private static GameRuleLibrary Configure(RuntimeFixture fixture, GamePluginPackage counter, GamePluginPackage replacement)
    {
        using var scope = fixture.Scope.Enter();
        new RegisterIoCDependencyMacroCommand().Execute();
        var packages = new[] { counter, replacement }.ToDictionary(package => package.Name, StringComparer.Ordinal);
        var library = new GameRuleLibrary(new TestCatalog(packages));
        RegisterIoCDependencyGamePlugins.RegisterRestore(name => packages[name], library.Prepare);
        return library;
    }

    [Fact]
    public async Task A_Failed_Deferred_Activation_Cleans_Up_Only_The_New_Mechanic()
    {
        await using var fixture = new RuntimeFixture(1);
        using (fixture.Scope.Enter()) new RegisterIoCDependencyMacroCommand().Execute();
        var host = fixture.Runtime.Start("game");
        var events = new List<string>();
        var fail = true;
        GamePluginPackage Package(string version, bool staged) => GamePluginPackage.Prepare(version, [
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
            Assert.Throws<InvalidOperationException>(() => RegisterIoCDependencyGamePlugins.Activate(Package("old", false)));
            RegisterIoCDependencyGamePlugins.Activate(Package("new", true));
            Assert.Equal(["start old"], events);
            Assert.Equal("start failed", Assert.Throws<InvalidOperationException>(Tick).Message);
            Assert.Equal(["start old", "start new", "stop new"], events);
            fail = false;
            Tick();
            Assert.Equal(["stop new", "start new"], events.TakeLast(2));
        }).WaitAsync(Timeout);
        await host.PauseAndSnapshot().WaitAsync(Timeout);
        Assert.Equal(["stop new", "stop old"], events.TakeLast(2));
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

    private sealed class CounterPlugin : IGamePlugin
    {
        public void Configure(IGamePluginRegistration registration)
        {
            registration.RegisterService(State, _ => new Counter());
            registration.RegisterMacro(Increment);
            registration.RunTick(Increment, _ => [], _ => false);
            registration.RegisterMacroStep(Increment, "Plugins.Counter.Step",
                (services, _) => new CallbackCommand(() => services.Resolve<Counter>(State.Key).Increment()));
            registration.RegisterSnapshotSection("counter", services => JsonValue.Create(services.Resolve<Counter>(State.Key).Value),
                (services, data) => services.Resolve<Counter>(State.Key).Value = data.GetValue<int>());
        }
    }

    [DependsOn("counter")]
    private sealed class IncrementExtension : IGamePlugin
    {
        public void Configure(IGamePluginRegistration registration)
        {
            registration.ActivateAfterTick();
            registration.RegisterMacroStep(Increment, "Plugins.Counter.ExtraIncrement",
                (services, _) => new CallbackCommand(() => services.Resolve<Counter>(State.Key).Value += 9));
        }
    }

    private sealed class BadPhasePlugin : IGamePlugin
    {
        public void Configure(IGamePluginRegistration registration) =>
            registration.RegisterMacroStep(new GamePluginMacro(Phase, typeof(string)), "Plugins.Tests.WrongSignature",
                (_, _) => new EmptyCommand());
    }

    private sealed class ConflictingKeysPlugin : IGamePlugin
    {
        public void Configure(IGamePluginRegistration registration) =>
            registration.RegisterCommand(State.Key, (_, _) => new EmptyCommand());
    }
}
