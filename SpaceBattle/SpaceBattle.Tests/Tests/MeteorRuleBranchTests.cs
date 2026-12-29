using System.Reflection;
using Moq;
using SpaceBattle.Meteors;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class MeteorRuleBranchTests
{
    [Fact]
    public void Round_Meteor_Moves_One_Step_Regardless_Of_Elapsed_Time()
    {
        var region = CreatePlugin("MeteorRegion", [-4, 4, 0, 1, 2]);
        var meteor = Item("Meteor", new Vector(0, 0));
        meteor.SetProperty("Velocity", new Vector(3, 0));
        Action<IGameItem, Vector> write = (item, position) => item.SetProperty("Position", position);
        var motion = CreatePlugin("MeteorMotion", [region, write]);
        var move = motion.GetType().GetMethod("Move")!;

        move.Invoke(motion, [meteor, 200L]);
        Assert.Equal(new Vector(3, 0), meteor.GetProperty("Position"));
        move.Invoke(motion, [meteor, 200L]);
        Assert.Equal(new Vector(4, 0), meteor.GetProperty("Position"));
    }

    [Fact]
    public void Meteor_Components_Reject_A_Missing_Dependency_Without_Publishing_An_Object()
    {
        var region = CreatePlugin("MeteorRegion", [-4, 4, 0, 1, 2]);
        var policy = CreatePlugin("MeteorSpawnPolicy", [2, 2, region]);
        var storage = new Mock<IGameItemStorage>(MockBehavior.Strict);
        Action<string, IReadOnlyDictionary<string, object>> create = (_, _) => throw new InvalidOperationException("Unexpected spawn");
        Action<IGameItem, Vector> writePosition = (_, _) => throw new InvalidOperationException("Unexpected movement");
        Func<string> nextId = () => throw new InvalidOperationException("Unexpected identifier allocation");
        VerifyPluginGuards("MeteorObjects", [policy, storage.Object, create, nextId], "policy", "storage", "create", "nextId");
        VerifyPluginGuards("MeteorMotion", [region, writePosition], "region", "writePosition");
        var objects = CreatePlugin("MeteorObjects", [policy, storage.Object, create, nextId]);
        var motion = CreatePlugin("MeteorMotion", [region, writePosition]);
        VerifyPluginGuards("MeteorField", [policy, objects, motion,
            Mock.Of<IBattleShipClassifier>(), Mock.Of<IProjectileCollisionDetector>(), new RoundMeteorSchedule(Mock.Of<IBattleRounds>(), 2)], "policy", "objects", "motion", "ships", "detector", "schedule");
        storage.VerifyNoOtherCalls();
    }

    [Fact]
    public void A_Meteor_Collides_Only_With_Operational_Ships_That_Have_A_Valid_Path()
    {
        var region = CreatePlugin("MeteorRegion", [-4, 4, 0, 1, 2]);
        var policy = CreatePlugin("MeteorSpawnPolicy", [2, 2, region]);
        var storage = new Mock<IGameItemStorage>(MockBehavior.Strict);
        var objects = CreatePlugin("MeteorObjects",
            [policy, storage.Object, (Action<string, IReadOnlyDictionary<string, object>>)((_, _) => { }), (Func<string>)(() => "meteor")]);
        var motion = CreatePlugin("MeteorMotion", [region, (Action<IGameItem, Vector>)((_, _) => { })]);
        var mine = Item("Meteor", new Vector(0, 0));
        var swept = Item("Ship", null);
        var stationary = Item("Ship", new Vector(2, 0));
        var invalid = Item("Ship", new Vector(3));
        var disabled = Item("Ship", new Vector(1, 0), destroyed: true);
        var items = new IGameItem[] { mine, swept, stationary, invalid, disabled, Item("Ship", null) };
        var sweptPath = new MovementSegment(new Vector(-1, 0), new Vector(1, 0));
        var frame = new WorldCollisionFrame(items, new Dictionary<IGameItem, MovementSegment> { [swept] = sweptPath });
        var detector = new Mock<IProjectileCollisionDetector>();
        detector.Setup(value => value.FirstHit(mine, It.IsAny<MovementSegment>(), It.IsAny<IEnumerable<(IGameItem, MovementSegment)>>()))
            .Returns((IGameItem _, MovementSegment path, IEnumerable<(IGameItem, MovementSegment)> candidates) =>
            {
                Assert.Equal(new MovementSegment(new Vector(0, 0), new Vector(0, 0)), path);
                var byItem = candidates.ToDictionary(candidate => candidate.Item1, candidate => candidate.Item2);
                Assert.Equal(2, byItem.Count);
                Assert.Equal(sweptPath, byItem[swept]);
                Assert.Equal(new MovementSegment(new Vector(2, 0), new Vector(2, 0)), byItem[stationary]);
                return null;
            });
        var classifier = Mock.Of<IBattleShipClassifier>(value => value.IsShip(It.IsAny<IGameItem>()) == true);
        var rule = CreatePlugin("MeteorField",
            [policy, objects, motion, classifier, detector.Object, new RoundMeteorSchedule(Mock.Of<IBattleRounds>(), 2)]);

        rule.GetType().GetMethod("Collide")!.Invoke(rule, [frame]);
        detector.Verify(value => value.FirstHit(mine, It.IsAny<MovementSegment>(), It.IsAny<IEnumerable<(IGameItem, MovementSegment)>>()), Times.Once);
        storage.VerifyNoOtherCalls();
    }

    private static object CreatePlugin(string name, object?[] arguments) =>
        typeof(MeteorsPlugin).Assembly.GetType("SpaceBattle.Meteors." + name, throwOnError: true)!
            .GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Single(constructor => constructor.GetParameters().Length == arguments.Length).Invoke(arguments);

    private static void VerifyPluginGuards(string name, object?[] arguments, params string[] parameters)
    {
        foreach (var (parameter, index) in parameters.Select((name, index) => (name, index)))
        {
            var values = (object?[])arguments.Clone();
            values[index] = null;
            var failure = Assert.Throws<TargetInvocationException>(() => CreatePlugin(name, values));
            Assert.Equal(parameter, Assert.IsType<ArgumentNullException>(failure.InnerException).ParamName);
        }
    }

    private static TestGameItem Item(string kind, Vector? position, bool destroyed = false)
    {
        var item = new TestGameItem();
        item.SetProperty("Kind", kind);
        if (position is not null) item.SetProperty("Position", position);
        item.SetProperty("Destroyed", destroyed);
        return item;
    }
}
