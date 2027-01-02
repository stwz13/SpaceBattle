using System.Text.Json;
using System.Text.Json.Nodes;
using Moq;
using SpaceBattle.Lib;
using SpaceBattle.Meteors;
using SpaceBattle.Plugins;

namespace SpaceBattle.Tests;

public sealed class BattlePluginContractTests
{
    [Fact]
    public void Missing_Embedded_Collision_Data_Is_A_Configuration_Error()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => GeneratedCollisionCatalog.Load(default, () => null));
        Assert.Contains("collision catalog", failure.Message);
    }

    [Fact]
    public void Parallel_Segments_Outside_The_Box_Never_Enter_It()
    {
        var box = GeneratedContactTree.Read(JsonSerializer.SerializeToElement(new[] { -1, -1, 1, 1 }));
        Assert.Null(box.FirstContact(new(-2, -2, 0, 4)));
        Assert.Null(box.FirstContact(new(2, -2, 0, 4)));
        Assert.Equal(.25m, box.FirstContact(new(-1, -2, 0, 4)));
    }

    [Fact]
    public void Missing_Position_Cannot_Supply_A_Stationary_Path()
    {
        var item = new TestGameItem();
        var frame = new WorldCollisionFrame([item], new Dictionary<IGameItem, MovementSegment>());
        var detector = new IndexedFrameCollisionDetector(Mock.Of<IProjectileCollisionDetector>());
        Assert.Empty(detector.FindContacts(frame, _ => true, _ => true, (_, _) => true));
    }

    [Fact]
    public void Frame_Detector_Skips_Pairs_That_Are_Both_Stationary()
    {
        var target = new TestGameItem();
        target.SetProperty("Position", new Vector(1, 0));
        var still = new TestGameItem();
        still.SetProperty("Position", new Vector(1, 0));
        var moving = new TestGameItem();
        var frame = new WorldCollisionFrame([target, still, moving], new Dictionary<IGameItem, MovementSegment>
        {
            [moving] = new(new Vector(0, 0), new Vector(1, 0))
        });
        var detector = new IndexedFrameCollisionDetector(new SegmentProjectileCollisionDetector());
        var contacts = detector.FindContacts(frame, item => item != target, item => item == target, (_, _) => true);
        Assert.Same(moving, Assert.Single(contacts).Source);
    }

    [Fact]
    public void Fleet_Templates_Of_One_Kind_Must_Share_Their_Snapshot_Fields()
    {
        const string json = """
            {"maxSize":1,"spawns":[{"x":0,"step":1},{"x":1,"step":1}],
             "templates":{"a":{"kind":"Ship","properties":{}},"b":{"kind":"Ship","properties":{"Energy":1}}}}
            """;
        var failure = Assert.Throws<ArgumentException>(() => StartingFleetCatalog.Parse(json, ["Ship"], []));
        Assert.Contains("same snapshot properties", failure.Message);
        Assert.Throws<JsonException>(() => StartingFleetCatalog.Embedded("null"));
    }

    [Fact]
    public void Meteor_Configuration_Distinguishes_Absent_From_Explicit_Null()
    {
        var registration = new Mock<IGamePluginRegistration>();
        new MeteorsPlugin().Configure(registration.Object);
        registration.Verify(r => r.RegisterRuleParameter(It.Is<GamePluginRule>(rule => rule.Name == "Battle.Meteors")));
        registration.SetupGet(r => r.ServerSettings).Returns(JsonSerializer.SerializeToElement(
            new MeteorFieldOptions { LeftX = -1, RightX = 1, MaxActive = 1 }));
        new MeteorsPlugin().Configure(registration.Object);
        registration.Verify(r => r.RegisterRuleParameter(It.Is<GamePluginRule>(rule =>
            rule.Name == "Battle.Meteors" && rule.Defaults.GetProperty("maxActive").GetInt32() == 1)), Times.Once);
        registration.SetupGet(r => r.ServerSettings).Returns(JsonSerializer.SerializeToElement<object?>(null));
        Assert.Throws<ArgumentException>(() => new MeteorsPlugin().Configure(registration.Object));
    }

    [Fact]
    public void Meteor_Impact_Records_The_Previous_State_Only_When_A_Journal_Is_Available()
    {
        var ship = new TestGameItem();
        var journal = new Mock<ITransactionUndo>();
        Action? rollback = null;
        journal.Setup(j => j.Record(It.IsAny<Action>())).Callback<Action>(undo => rollback = undo);
        var services = new Mock<IGamePluginServices>();
        services.SetupGet(value => value.Undo).Returns(journal.Object);
        CollisionRules.Destroy(services.Object, ship).Execute();
        Assert.True(BattleItemProperties.IsDestroyed(ship));
        Assert.NotNull(rollback);
        rollback();
        Assert.False(BattleItemProperties.IsDestroyed(ship));
        CollisionRules.Destroy(Mock.Of<IGamePluginServices>(), ship).Execute();
        Assert.True(BattleItemProperties.IsDestroyed(ship));
        journal.Verify(j => j.Record(It.IsAny<Action>()), Times.Once);
    }

    [Fact]
    public void Missing_Round_Limits_And_Null_Projectile_Data_Are_Rejected()
    {
        var services = new Mock<IGamePluginServices>();
        services.Setup(s => s.Resolve<IReadOnlyDictionary<string, JsonElement>>(It.IsAny<string>()))
            .Returns(new Dictionary<string, JsonElement>());
        var create = Factory<IBattleTiming>(new BattleLimitsMechanic(new BattleLimitsRule(), () => null!));
        Assert.Throws<InvalidOperationException>(() => create(services.Object));

        var timing = new RoundBattleTiming(Mock.Of<IProjectileLifecycle>(), new BattleLimits(10, 2), Mock.Of<IBattleRounds>());
        Assert.Throws<FormatException>(() => timing.Restore(null!));
    }

    [Fact]
    public void A_Single_Player_Cannot_Start_A_Duel()
    {
        var services = new Mock<IGamePluginServices>();
        services.Setup(s => s.Resolve<IReadOnlyList<string>>(GamePluginDependencies.Participants)).Returns(new[] { "only" });
        var create = Factory<RuleDrivenBattleProgress>(new BattleRulesPlugin());
        Assert.Throws<ArgumentException>(() => create(services.Object));
    }

    [Fact]
    public void Restoring_A_Waiting_Battle_Does_Not_Start_Its_Clock()
    {
        var registration = new Mock<IGamePluginRegistration>();
        new BattleRulesPlugin().Configure(registration.Object);
        var section = registration.Invocations.Single(call => call.Method.Name == "RegisterSnapshotSection"
            && Equals(call.Arguments[0], "battleProgress"));
        var restore = (Action<IGamePluginServices, JsonNode>)section.Arguments[2];
        var services = new Mock<IGamePluginServices>(MockBehavior.Strict);
        var tracker = new Mock<IRestorableBattleProgressTracker>();
        services.Setup(s => s.Resolve<RuleDrivenBattleProgress>(It.IsAny<string>()))
            .Returns(new RuleDrivenBattleProgress(tracker.Object));
        var waiting = new BattleProgress(false, false, null);
        restore(services.Object, JsonSerializer.SerializeToNode(waiting)!);
        tracker.Verify(t => t.Restore(waiting), Times.Once);
    }

    [Fact]
    public void No_Outcome_And_An_Empty_Fleet_Yield_No_Result_Or_Turn()
    {
        var services = new Mock<IGamePluginServices>();
        services.Setup(s => s.Resolve<Func<BattleOutcome?>>(BattleMechanicDependencies.Outcome.Key)).Returns((Func<BattleOutcome?>)(() => null));
        services.Setup(s => s.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage)).Returns(new GameItemStorage());
        services.Setup(s => s.Resolve<IBattleShipClassifier>(BattleServices.Ships.Key)).Returns(Mock.Of<IBattleShipClassifier>());
        services.Setup(s => s.Resolve<IAuthorizationPolicy>(AuthorizationDependencies.Policy)).Returns(Mock.Of<IAuthorizationPolicy>());
        var player = new PlayerIdentity("p", "g", false);
        var plugin = new BattlePresentationPlugin();
        Assert.Null(Factory<Func<PlayerIdentity, JsonObject?>>(plugin, GameProjections.Result)(services.Object)(player));
        Assert.Null(Factory<Func<PlayerIdentity, JsonObject?>>(plugin, GameProjections.ProgramTurn)(services.Object)(player));
    }

    private static Func<IGamePluginServices, T> Factory<T>(IGamePlugin plugin, GamePluginService<T>? service = null) where T : class
    {
        var registration = new Mock<IGamePluginRegistration>();
        plugin.Configure(registration.Object);
        var call = registration.Invocations.Single(entry => entry.Method.Name == "RegisterService"
            && entry.Arguments[0] is GamePluginService<T> key && (service is null || key.Key == service.Key));
        return (Func<IGamePluginServices, T>)call.Arguments[1];
    }
}
