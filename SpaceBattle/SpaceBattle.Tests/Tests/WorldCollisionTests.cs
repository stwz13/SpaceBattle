using App;
using App.Scopes;
using SpaceBattle.Lib;
using LibCommand = Platform.Runtime.ICommand;

namespace SpaceBattle.Tests;

public sealed class WorldCollisionTests
{
    private const string TreeKey = "Collisions.Test";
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
        Configure([5, 0, -10, 0]);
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
        Configure([6, 3, -10, -5]);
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
        Configure([0, 0, -1, 0], [0, 0, 1, 0]);
        var hits = CaptureHits(context => context.GetItem("Source").SetProperty("Destroyed", true));
        var both = AddItem("both", "both", 1, 0);
        Segments().Record(both, new Vector(0, 0), new Vector(1, 0));
        var other = AddItem("other", "source", 0, 0);
        _storage.Add("alias", other);
        var secondTarget = AddItem("second", "target", 0, 0);
        var destroyed = new TestGameItem();
        destroyed.SetProperty("Destroyed", true);
        _storage.Add("destroyed", destroyed);

        Tick().Execute();

        Assert.Collection(hits,
            hit =>
            {
                Assert.Same(both, hit.GetItem("Target"));
                Assert.Same(other, hit.GetItem("Source"));
            },
            hit =>
            {
                Assert.Same(secondTarget, hit.GetItem("Target"));
                Assert.Same(both, hit.GetItem("Source"));
            });
    }

    [Fact]
    public void Grid_Preserves_Table_Hits_When_The_Figures_Centers_Never_Touch()
    {
        using var scope = _scope.Enter();
        Configure([5, 3, -2, 0], [0, 0, 0, 0]);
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
    public void Custom_Indexes_Still_Receive_Moving_Pairs_Without_Known_Bounds()
    {
        using var scope = _scope.Enter();
        var index = new Moq.Mock<ICollisionIndex>();
        index.Setup(value => value.Contains(Moq.It.IsAny<IEnumerable<int>>())).Returns(true);
        Configure(index.Object);
        var hits = CaptureHits();
        var target = AddItem("target", "target", 10_000, -10_000);
        var source = AddItem("source", "source", 0, 0);
        Segments().Record(target, new Vector(9_999, -10_000), new Vector(10_000, -10_000));

        Tick().Execute();

        Assert.Same(source, Assert.Single(hits).GetItem("Source"));
        index.Verify(value => value.Contains(Moq.It.IsAny<IEnumerable<int>>()), Moq.Times.Once);
    }

    [Fact]
    public void Each_Game_Consumes_Its_Own_Segments()
    {
        using var scope = _scope.Enter();
        Configure([5, 0, -10, 0]);
        var hits = CaptureHits();
        AddItem("target", "target", 5, 0);
        var source = AddItem("source", "source", 0, 0);
        var firstGameSegments = Segments();
        firstGameSegments.Record(source, new Vector(10, 0), new Vector(0, 0));

        using (new GameScope(Ioc.Resolve<object>("IoC.Scope.Create")).Enter())
        {
            RegisterPhase();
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
    public void Collision_Keys_Validate_Their_Arguments()
    {
        using var scope = _scope.Enter();
        RegisterPhase();

        Assert.Throws<ArgumentException>(() => Ioc.Resolve<LibCommand>(WorldCollisionDependencies.Check));
        Assert.Throws<ArgumentException>(() => Ioc.Resolve<LibCommand>(WorldCollisionDependencies.Check, new object()));
        Assert.Throws<ArgumentException>(() => Ioc.Resolve<LibCommand>(WorldCollisionDependencies.CheckFrame));
        Assert.Throws<ArgumentException>(() => Ioc.Resolve<LibCommand>(WorldCollisionDependencies.CheckFrame, new object()));
        Assert.Throws<ArgumentException>(() =>
            Ioc.Resolve<WorldMovementSegments>(WorldCollisionDependencies.MovementSegments, "unexpected"));
    }

    [Fact]
    public void Collision_Rules_Share_One_Frame_And_Consume_It_Once()
    {
        using var scope = _scope.Enter();
        var frames = new List<WorldCollisionFrame>();
        var item = AddItem("item", "source", 8, 0);
        new RegisterIoCDependencyWorldCollisionRules([
            frame => new DelegateStep(() => frames.Add(frame)),
            frame => new DelegateStep(() => frames.Add(frame))
        ]).Execute();
        Segments().Record(item, new Vector(0, 0), new Vector(8, 0));
        var phase = Ioc.Resolve<LibCommand>(WorldCollisionDependencies.Check, _storage.GetSnapshot());

        phase.Execute();
        phase.Execute();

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

    private void Configure(params int[][] vectors) => Configure(new CollisionTree(vectors));

    private void Configure(ICollisionIndex index)
    {
        new RegisterIoCDependencyGameWorld(new GameWorld("battle", _storage)).Execute();
        new RegisterIoCDependencyMacroCommand().Execute();
        new RegisterIoCDependencyActionConfigurations(Path.Combine(AppContext.BaseDirectory, "Config")).Execute();
        new RegisterIoCDependencyGameTicks(
            () => Ioc.Resolve<string[]>("Tick.Config").Where(phase => phase == WorldCollisionDependencies.Check).ToArray(),
            () => [_storage.GetSnapshot()]).Execute();
        RegisterPhase();
        Register(TreeKey, _ => index);
    }

    private static void RegisterPhase() =>
        new RegisterIoCDependencyWorldCollisionRules([frame =>
        {
            var index = Ioc.Resolve<ICollisionIndex>(TreeKey);
            Func<IGameItem, bool> targets = item => item.GetProperty("Role") is "target" or "both";
            Func<IGameItem, bool> sources = item => item.GetProperty("Role") is "source" or "both";
            Func<IGameItem, IGameItem, Func<Vector>, global::Platform.Runtime.ICommand> hit = (target, source, offset) =>
                new CollisionCommand(index, offset, new CallbackCommand(() =>
                    Ioc.Resolve<global::Platform.Runtime.ICommand>(CommandContextDependencies.Action, "Hit", new CommandContext(
                        new Dictionary<string, IGameItem> { ["Target"] = target, ["Source"] = source })).Execute()));
            var padding = typeof(CollisionTree).GetProperty("SweepPadding",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            return Assert.IsAssignableFrom<global::Platform.Runtime.ICommand>(ExtensionDependencyBranchTests.CreateLib(typeof(CollisionTree).Assembly,
                "CheckWorldCollisionsCommand", [frame, targets, sources, hit, index is CollisionTree ? padding!.GetValue(index) : null]));
        }]).Execute();

    private TestGameItem AddItem(string id, string role, int x, int y)
    {
        var item = new TestGameItem();
        item.SetProperty("Role", role);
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
        Ioc.Resolve<WorldMovementSegments>(WorldCollisionDependencies.MovementSegments);

    private static LibCommand Tick() => Ioc.Resolve<LibCommand>(GameTickDependencies.Step);

    private static void Register(string key, Func<object[], object> strategy) =>
        Ioc.Resolve<App.ICommand>("IoC.Register", key, strategy).Execute();
}
