using System.Text.Json.Nodes;
using Moq;
using SpaceBattle.Lib;
using Ioc = App.Ioc;

namespace SpaceBattle.Tests;

public sealed class PluginScopeContractTests
{
    [Fact]
    public void Schema_rejects_a_reader_that_returns_no_document()
    {
        var reader = new Mock<IGameInputFacade>();
        reader.Setup(input => input.ReadDocument(It.IsAny<string>(), It.IsAny<string?>()))
            .Returns((IReadOnlyDictionary<string, object?>)null!);
        Assert.Throws<FormatException>(() => GameObjectRuleSchema.Load(GameObjectRuleSchema.DefaultPath, null, null, reader.Object));
    }

    [Fact]
    public void Role_command_denies_access_when_policy_is_missing()
    {
        var registration = new Mock<IGamePluginRegistration>();
        registration.Object.RegisterRoleCommand("Inspect", [new("source", "Inspect", _ => "ship")],
            (_, _, _) => throw new InvalidOperationException("Command should not be composed."));
        var factory = Assert.IsType<Func<IGamePluginServices, object[], ICommand>>(
            Assert.Single(registration.Invocations).Arguments[1]);
        var failure = Assert.Throws<UnauthorizedAccessException>(() =>
            factory(Mock.Of<IGamePluginServices>(), [Mock.Of<IAuthenticatedMessage>()]));
        Assert.Contains("policy", failure.Message);
    }

    [Fact]
    public void Chaining_service_inputs_keeps_the_first_dependency()
    {
        var left = GamePluginService<string>.Declare("Plugins.Pair.Left");
        var right = GamePluginService<string>.Declare("Plugins.Pair.Right");
        var both = GamePluginService<string>.Declare("Plugins.Pair.Both").Using(left).Using(right);
        var package = GamePluginPackage.Prepare("pair", [new GameMechanic(r =>
        {
            r.RegisterService(right, _ => "right");
            r.RegisterService(both, _ => "both");
        })]);
        var catalog = new Mock<IGamePluginCatalog>();
        catalog.Setup(value => value.Load(package.Name)).Returns(package);
        var failure = Assert.Throws<InvalidOperationException>(() => new GameRuleLibrary(catalog.Object)
            .Prepare(new GameActionRules(new Dictionary<string, string[]>(), plugins: [package.Name])));
        Assert.Contains(left.Key, failure.Message);
    }

    [Fact]
    public async Task Missing_untyped_dependency_prevents_publication()
    {
        await using var fixture = new RuntimeFixture();
        using var scope = fixture.Resolve<IManagedGame>(GameDependencies.Create, "game").Scope.Enter();
        const string key = "Plugins.Audit.Missing";
        var package = GamePluginPackage.Prepare("audit", [new GameMechanic(r =>
        {
            r.RequireDependency(key);
            r.RegisterCommand("Plugins.Audit.Check", (_, _) => new EmptyCommand());
        })]);
        var failure = Assert.Throws<InvalidOperationException>(() => RegisterIoCDependencyGamePlugins.Activate(package));
        Assert.Contains(key, failure.Message);
        Assert.Empty(RegisterIoCDependencyGamePlugins.ReadConfiguration().Packages);
    }

    [Fact]
    public async Task State_restore_rejects_unknown_and_null_sections_before_scheduling()
    {
        await using var fixture = new RuntimeFixture();
        using var scope = fixture.Resolve<IManagedGame>(GameDependencies.Create, "game").Scope.Enter();
        var receiver = new Mock<ICommandReceiver>(MockBehavior.Strict);
        RuntimeFixture.Register(SerializationDependencies.AfterRestoreItems, _ => receiver.Object);
        var package = GamePluginPackage.Prepare("score", [new GameMechanic(r =>
            r.RegisterSnapshotSection("score", _ => null, (_, _) => { }))]);
        RegisterIoCDependencyGamePlugins.Activate(package);
        const string restore = "Serialization.RestoreExtension.pluginState";
        foreach (var state in new[] { new JsonObject { ["unknown"] = 1 }, new JsonObject { ["score"] = null } })
        {
            var failure = Assert.Throws<FormatException>(() => Ioc.Resolve<ICommand>(restore, state).Execute());
            Assert.Contains(Assert.Single(state).Key, failure.Message);
        }
        receiver.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task A_missing_required_section_prevents_snapshot_capture()
    {
        await using var fixture = new RuntimeFixture();
        var game = fixture.Resolve<IManagedGame>(GameDependencies.Create, "game");
        using var scope = game.Scope.Enter();
        RegisterIoCDependencyGamePlugins.Activate(GamePluginPackage.Prepare("score", [new MissingScore()]));
        var snapshot = Ioc.Resolve<ICommand>(SerializationDependencies.Snapshot, game, (Action<string>)(_ => { }));
        Assert.Contains("score", Assert.Throws<FormatException>(() => snapshot.Execute()).Message);
    }

    private static GameRulePlan EmptyPlan() => new GameRuleLibrary(Mock.Of<IGamePluginCatalog>())
        .Prepare(new GameActionRules(new Dictionary<string, string[]>(), availableActions: []));

    [Fact]
    public async Task Removing_tick_during_activation_keeps_the_new_configuration_idle()
    {
        var activation = new Mock<IGameActivation>();
        var idle = EmptyPlan();
        activation.Setup(value => value.Activate()).Callback(() => RegisterIoCDependencyGamePlugins.Apply(idle, running: false));
        await using var fixture = new RuntimeFixture(activation: _ => activation.Object);
        using (fixture.Scope.Enter()) new RegisterIoCDependencyMacroCommand().Execute();
        var game = fixture.Resolve<IManagedGame>(GameDependencies.Create, "game");
        var macro = new GamePluginMacro("Plugins.Clock.Step");
        var clock = GamePluginPackage.Prepare("clock", [new GameMechanic(r =>
        {
            r.RegisterMacro(macro);
            r.RunTick(macro, _ => [], _ => true);
        })]);
        var catalog = new Mock<IGamePluginCatalog>();
        catalog.Setup(value => value.Load(clock.Name)).Returns(clock);
        var plan = new GameRuleLibrary(catalog.Object).Prepare(
            new GameActionRules(new Dictionary<string, string[]>(), plugins: [clock.Name]));
        using (game.Scope.Enter()) RegisterIoCDependencyGamePlugins.Apply(plan, running: false);
        var host = fixture.Runtime.Start(game);
        await host.Enqueue(() => Assert.Same(idle.Rules, RegisterIoCDependencyGamePlugins.ReadConfiguration().Rules))
            .WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task Pending_package_without_a_plan_stays_distinct_from_new_rules()
    {
        await using var fixture = new RuntimeFixture();
        var game = fixture.Resolve<IManagedGame>(GameDependencies.Create, "game");
        using var scope = game.Scope.Enter();
        var package = GamePluginPackage.Prepare("deferred", [new GameMechanic(r =>
        {
            r.ActivateAfterTick();
            r.RegisterCommand("Plugins.Deferred.Check", (_, _) => new EmptyCommand());
        })]);
        RegisterIoCDependencyGamePlugins.Activate(package);
        RegisterIoCDependencyGamePlugins.Apply(EmptyPlan(), running: false);
        JsonNode? pending = null;
        Ioc.Resolve<ICommand>(SerializationDependencies.Snapshot, game, (Action<string>)(json =>
            pending = JsonNode.Parse(json)!["extensions"]!["pendingGamePlugins"])).Execute();
        Assert.Null(pending!["plan"]);
        Assert.Equal(package.Name, pending["packages"]![0]!.GetValue<string>());
    }

    [Fact]
    public async Task Empty_selection_needs_a_rule_preparer_when_rules_are_already_active()
    {
        await using var fixture = new RuntimeFixture();
        using (fixture.Scope.Enter())
            RegisterIoCDependencyGamePlugins.RegisterRestore(_ => throw new InvalidOperationException());
        using var scope = fixture.Resolve<IManagedGame>(GameDependencies.Create, "game").Scope.Enter();
        var plan = EmptyPlan();
        RegisterIoCDependencyGamePlugins.Apply(plan, running: false);
        var restore = Ioc.Resolve<ICommand>("Serialization.RestoreExtension.gamePlugins", new JsonArray());
        Assert.Throws<FormatException>(() => restore.Execute());
        Assert.Same(plan.Rules, RegisterIoCDependencyGamePlugins.ReadConfiguration().Rules);
    }

    [Fact]
    public async Task Empty_selection_restores_an_explicit_plan_without_loading_packages()
    {
        await using var fixture = new RuntimeFixture();
        var prepared = EmptyPlan();
        using (fixture.Scope.Enter())
            RegisterIoCDependencyGamePlugins.RegisterRestore(_ => throw new NotSupportedException(), _ => prepared);
        using var scope = fixture.Resolve<IManagedGame>(GameDependencies.Create, "game").Scope.Enter();
        RegisterIoCDependencyGamePlugins.Apply(EmptyPlan(), running: false);
        RuntimeFixture.Register("GamePlugins.PreparedPackages", _ => new Dictionary<string, GamePluginPackage>());
        Ioc.Resolve<ICommand>("Serialization.RestoreExtension.gamePlugins", new JsonArray()).Execute();
        Assert.Same(prepared.Rules, RegisterIoCDependencyGamePlugins.ReadConfiguration().Rules);
    }

    private sealed class MissingScore : IVersionedGamePlugin
    {
        public PluginProfile Profile => new() { Sections = [new PluginSectionSchema("score", 1, true, _ => true)] };
        public void Configure(IGamePluginRegistration registration) =>
            registration.RegisterSnapshotSection("score", _ => null, (_, _) => { });
    }

    [Fact]
    public async Task Bounded_routing_ignores_stopped_hosts()
    {
        await using var fixture = new RuntimeFixture(1);
        using var scope = fixture.Scope.Enter();
        using var child = new GameScope(Ioc.Resolve<object>("IoC.Scope.Create")).Enter();
        var stopped = new Mock<IManagedGameHost>(MockBehavior.Strict);
        stopped.SetupGet(host => host.State).Returns(StoppedHostPhase.Instance);
        var registry = new Mock<IManagedGameRegistry>();
        registry.SetupGet(value => value.Games).Returns([stopped.Object]);
        RuntimeFixture.Register(RuntimeServiceDependencies.Registry, _ => registry.Object);
        new RegisterIoCDependencyBoundedLoadRouting(0).Execute();
        Assert.NotNull(Ioc.Resolve<IServerThread>(RoutingDependencies.Thread, "new"));
        stopped.VerifyGet(host => host.State, Times.AtLeastOnce);
    }
}
