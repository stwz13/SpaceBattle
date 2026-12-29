using App;
using App.Scopes;
using Moq;
using SpaceBattle.Lib;
using SpaceBattle.Plugins;
using System.Text.Json;
using LibCommand = Platform.Runtime.ICommand;

namespace SpaceBattle.Tests;

public sealed class WorldCollisionTests
{
    private readonly GameScope _scope;
    private readonly GameItemStorage _storage = new();

    public WorldCollisionTests()
    {
        new InitCommand().Execute();
        _scope = new GameScope(Ioc.Resolve<object>("IoC.Scope.Create"));
    }

    [Fact]
    public void Configured_Tick_Applies_Hit_On_A_Crossing_And_Does_Not_Replay_The_Path()
    {
        using var scope = _scope.Enter();
        Configure();
        new RegisterIoCDependencyContextActionComposition().Execute();
        new RegisterIoCDependencyCodeGeneration().Execute();
        new RegisterIoCDependencyGeneratedStrategiesWithAdapters([typeof(DestroyIfDeadCommand).Assembly],
            [typeof(IDamageTarget), typeof(IDamageSource)], []).Execute();
        new RegisterIoCDependencyDamageContextCommand("Context.ApplyDamage", "Target", "Source").Execute();
        new RegisterIoCDependencyContextCommand("Context.DestroyIfDead",
            GeneratedNames.CommandDependency(typeof(DestroyIfDeadCommand)), "Target").Execute();
        var ship = AddItem("ship", "target", 5, 0);
        ship.SetProperty("Health", 10);
        ship.SetProperty("Destroyed", false);
        var torpedo = AddItem("torpedo", "source", 0, 0);
        torpedo.SetProperty("Damage", 4);
        torpedo.SetProperty("Velocity", new Vector(0, 0));
        var segments = Segments();
        segments.Record(torpedo, new Vector(10, 0), new Vector(0, 0));
        var tick = Tick();

        tick.Execute();

        Assert.Equal(6, ship.GetProperty("Health"));

        tick.Execute();

        Assert.Equal(6, ship.GetProperty("Health"));
    }

    [Fact]
    public void Tick_Uses_Relative_Movement_Of_Both_Objects_And_Preserves_Their_Roles()
    {
        using var scope = _scope.Enter();
        Configure();
        var hits = CaptureHits();
        var target = AddItem("target", "target", 4, 2);
        var source = AddItem("source", "source", 0, 0);
        var outsider = new TestGameItem();
        outsider.SetProperty("Role", "other");
        _storage.Add("outsider", outsider);
        var start = new Vector(0, 0);
        var end = new Vector(4, 2);
        Segments().Record(target, start, end);
        Segments().Record(source, new Vector(6, 3), new Vector(0, 0));
        start.Coordinates[0] = 20;
        end.Coordinates[1] = 20;
        var tick = Tick();

        tick.Execute();

        var hit = Assert.Single(hits);
        Assert.Same(target, hit.GetItem("Target"));
        Assert.Same(source, hit.GetItem("Source"));

        Segments().Record(target, new Vector(0, 0), new Vector(4, 2));
        Segments().Record(source, new Vector(6, 3), new Vector(10, 5));
        source.SetProperty("Position", new Vector(10, 5));
        tick.Execute();

        Assert.Single(hits);
    }

    [Fact]
    public void Tick_Skips_The_Same_Object_And_Objects_Destroyed_By_Earlier_Hits()
    {
        using var scope = _scope.Enter();
        Configure();
        var hits = CaptureHits(context => context.GetItem("Target").SetProperty("Destroyed", true));
        var both = AddItem("both", "both", 10, 0, owner: "p1");
        var other = AddItem("other", "source", 10, 0, owner: "p1");
        var firstTarget = AddItem("first", "target", 5, 0, owner: "p2");
        var secondTarget = AddItem("second", "target", 8, 0, owner: "p2");
        Segments().Record(both, new Vector(0, 0), new Vector(10, 0));
        Segments().Record(other, new Vector(0, 0), new Vector(10, 0));

        Tick().Execute();

        Assert.Collection(hits,
            hit =>
            {
                Assert.Same(firstTarget, hit.GetItem("Target"));
                Assert.Same(both, hit.GetItem("Source"));
            },
            hit =>
            {
                Assert.Same(secondTarget, hit.GetItem("Target"));
                Assert.Same(other, hit.GetItem("Source"));
            });
    }

    [Fact]
    public void Grid_Preserves_Shape_Contacts_When_The_Figures_Centers_Never_Touch()
    {
        using var scope = _scope.Enter();
        var box = GeneratedContactTree.Read(JsonSerializer.SerializeToElement(new[] { -6, -6, 6, 6 }));
        var catalog = new GeneratedCollisionCatalog(new Dictionary<string, int[]>(), [[box]]);
        Configure(new SegmentProjectileCollisionDetector(catalog));
        var hits = CaptureHits();
        var target = AddItem("target", "target", -1, -2);
        var source = AddItem("moving", "source", 2, 1);
        AddItem("stationary-overlap", "source", -1, -2);
        AddItem("remote", "source", int.MaxValue, int.MaxValue);
        Segments().Record(source, new Vector(4, 1), new Vector(2, 1));

        Tick().Execute();

        var hit = Assert.Single(hits);
        Assert.Same(target, hit.GetItem("Target"));
        Assert.Same(source, hit.GetItem("Source"));
    }

    [Fact]
    public void Each_Game_Consumes_Its_Own_Segments()
    {
        var otherGame = new GameScope(Ioc.Resolve<object>("IoC.Scope.Create"));
        using var scope = _scope.Enter();
        Configure();
        var hits = CaptureHits();
        AddItem("target", "target", 5, 0);
        var source = AddItem("source", "source", 0, 0);
        var firstGameSegments = Segments();
        firstGameSegments.Record(source, new Vector(10, 0), new Vector(0, 0));

        using (otherGame.Enter())
        {
            Configure(game: otherGame);
            Assert.NotSame(firstGameSegments, Segments());
            Tick().Execute();
        }

        Assert.Empty(hits);
        Tick().Execute();
        Assert.Single(hits);
    }

    [Fact]
    public void Stock_Segments_Reject_Invalid_Positions_And_A_Second_Step_Before_The_Tick()
    {
        var segments = new WorldMovementSegments();
        var item = new TestGameItem();
        var position = new Vector(0, 0);
        Assert.Throws<ArgumentException>(() => segments.Record(item, position, new Vector(1)));
        segments.Record(item, position, position);
        Assert.Throws<InvalidOperationException>(() => segments.Record(item, position, position));
    }

    [Fact]
    public void Collision_Frame_Macro_Requires_A_Frame()
    {
        using var scope = _scope.Enter();
        Configure();

        Assert.Throws<ArgumentException>(() => Ioc.Resolve<LibCommand>(WorldCollisionDependencies.CheckFrame));
        Assert.Throws<ArgumentException>(() => Ioc.Resolve<LibCommand>(WorldCollisionDependencies.CheckFrame, new object()));
    }

    [Fact]
    public void Collision_Rules_Share_One_Frame_And_Consume_It_Once()
    {
        using var scope = _scope.Enter();
        var frames = new List<WorldCollisionFrame>();
        var item = AddItem("item", "source", 8, 0);
        InstallCollisionPlugins(_scope, registration =>
        {
            registration.RegisterMacroStep(BattleMechanicDependencies.CollisionFrameMacro, "Plugins.Test.FirstFrame",
                (_, args) => new DelegateStep(() => frames.Add((WorldCollisionFrame)args[0])));
            registration.RegisterMacroStep(BattleMechanicDependencies.CollisionFrameMacro, "Plugins.Test.SecondFrame",
                (_, args) => new DelegateStep(() => frames.Add((WorldCollisionFrame)args[0])));
        });
        Segments().Record(item, new Vector(0, 0), new Vector(8, 0));
        var phase = Ioc.Resolve<LibCommand>(WorldCollisionDependencies.Check, _storage.GetSnapshot());

        phase.Execute();
        phase.Execute();

        Assert.Equal(4, frames.Count);
        Assert.Same(frames[0], frames[1]);
        Assert.Equal(8, frames[0].PathFor(item).DeltaX);
        Assert.Same(frames[2], frames[3]);
        Assert.Equal(0, frames[2].PathFor(item).DeltaX);
    }

    [Fact]
    public void The_Stock_Tracker_Starts_A_New_Interval_After_Collisions()
    {
        using var scope = _scope.Enter();
        Configure();
        var item = AddItem("item", "source", 8, 0);
        var start = new Vector(0, 0);
        var end = new Vector(8, 0);
        var segments = Segments();
        segments.Record(item, start, end);

        Assert.Throws<InvalidOperationException>(() => segments.Record(item, end, start));
        Tick().Execute();
        segments.Record(item, end, start);
        Assert.Throws<InvalidOperationException>(() => segments.Record(item, start, end));
    }

    private void Configure(IProjectileCollisionDetector? detector = null, GameScope? game = null)
    {
        new RegisterIoCDependencyGameWorld(new GameWorld("battle", _storage)).Execute();
        new RegisterIoCDependencyMacroCommand().Execute();
        new RegisterIoCDependencyActionConfigurations(Path.Combine(AppContext.BaseDirectory, "Config")).Execute();
        new RegisterIoCDependencyGameTicks(
            () => Ioc.Resolve<string[]>("Tick.Config").Where(phase => phase == WorldCollisionDependencies.Check).ToArray(),
            () => [_storage.GetSnapshot()]).Execute();
        InstallCollisionPlugins(game ?? _scope, registration => RegisterHits(registration, detector));
    }

    private static void InstallCollisionPlugins(GameScope scope, Action<IGamePluginRegistration> configureFrame)
    {
        var package = GamePluginPackage.Prepare("collision-test", [new SingleStepPathsPlugin(), new CollisionPlugin(),
            new GameMechanic(registration =>
            {
                registration.RegisterMacro(BattleMechanicDependencies.CollisionsMacro);
                configureFrame(registration);
            })]);
        var plugins = ExtensionDependencyBranchTests.CreateLib(typeof(GameScope).Assembly, "GamePluginScope", [scope]);
        var restore = plugins.GetType().GetMethod("Restore")!
            .CreateDelegate<Action<GamePluginPackage[], GameRulePlan?, bool>>(plugins);
        restore([package], null, false);
    }

    private static void RegisterHits(IGamePluginRegistration registration, IProjectileCollisionDetector? detector)
    {
        var ships = new Mock<IBattleShipClassifier>();
        ships.Setup(value => value.IsShip(It.IsAny<IGameItem>()))
            .Returns((IGameItem item) => item.GetProperty("Role") is "target" or "both");
        var projectiles = new Mock<IProjectileLifecycle>();
        projectiles.Setup(value => value.IsFlying(It.IsAny<IGameItem>()))
            .Returns((IGameItem item) => item.GetProperty("Role") is "source" or "both");
        Func<IGameItem, IGameItem, LibCommand> hit = (source, target) =>
            Ioc.Resolve<LibCommand>(CommandContextDependencies.Action, "Hit", new CommandContext(
                new Dictionary<string, IGameItem> { ["Target"] = target, ["Source"] = source }));
        registration.RegisterMacroStep(BattleMechanicDependencies.CollisionFrameMacro, "Plugins.Test.ApplyHit",
            (services, args) => Assert.IsAssignableFrom<LibCommand>(ExtensionDependencyBranchTests.CreateLib(
                typeof(ProjectileLifetimeFactory).Assembly, "CheckProjectileHitsCommand",
                [args[0], projectiles.Object, ships.Object, detector is null
                    ? services.Resolve<IFrameCollisionDetector>(CollisionDependencies.FrameDetector.Key)
                    : new IndexedFrameCollisionDetector(detector), hit])));
    }

    private TestGameItem AddItem(string id, string role, int x, int y, string? owner = null)
    {
        var item = new TestGameItem();
        item.SetProperty("Role", role);
        item.SetProperty("Owner", owner ?? id);
        item.SetProperty("Position", new Vector(x, y));
        _storage.Add(id, item);
        return item;
    }

    private static List<ICommandContext> CaptureHits(Action<ICommandContext>? onHit = null)
    {
        var hits = new List<ICommandContext>();
        Register(CommandContextDependencies.Action, args =>
        {
            Assert.Equal("Hit", args[0]);
            var context = Assert.IsAssignableFrom<ICommandContext>(args[1]);
            return new DelegateStep(() =>
            {
                hits.Add(context);
                onHit?.Invoke(context);
            });
        });
        return hits;
    }

    private static WorldMovementSegments Segments() =>
        Ioc.Resolve<WorldMovementSegments>("Plugins.Movement.SingleStepPaths");

    private static LibCommand Tick() => Ioc.Resolve<LibCommand>(GameTickDependencies.Step);

    private static void Register(string key, Func<object[], object> strategy) =>
        Ioc.Resolve<App.ICommand>("IoC.Register", key, strategy).Execute();
}
