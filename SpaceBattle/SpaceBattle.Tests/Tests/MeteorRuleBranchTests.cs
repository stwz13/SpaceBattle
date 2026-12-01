using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class MeteorRuleBranchTests
{
    [Fact]
    public void Meteor_Components_Reject_A_Missing_Dependency_Without_Publishing_An_Object()
    {
        var region = ExtensionDependencyBranchTests.CreateLib("MeteorRegion", [-4, 4, 0, 1, 2]);
        var policy = ExtensionDependencyBranchTests.CreateLib("MeteorSpawnPolicy", [TimeSpan.FromSeconds(2), 2, 2, region]);
        var storage = new Mock<IGameItemStorage>(MockBehavior.Strict);
        Action<string, IReadOnlyDictionary<string, object>> create = (_, _) => throw new InvalidOperationException("Unexpected spawn");
        Action<IGameItem, Vector, Vector> record = (_, _, _) => throw new InvalidOperationException("Unexpected movement");
        ExtensionDependencyBranchTests.VerifyGuards("MeteorObjects", [policy, storage.Object, create], "policy", "storage", "create");
        ExtensionDependencyBranchTests.VerifyGuards("MeteorMotion", [region, record], "region", "record");
        ExtensionDependencyBranchTests.VerifyGuards("MeteorMovementAdapter", [new TestGameItem(), new Vector(1, 0)], "item");
        var objects = ExtensionDependencyBranchTests.CreateLib("MeteorObjects", [policy, storage.Object, create]);
        var motion = ExtensionDependencyBranchTests.CreateLib("MeteorMotion", [region, record]);
        ExtensionDependencyBranchTests.VerifyGuards("MeteorField", [policy, objects, motion,
            Mock.Of<IBattleShipClassifier>(), Mock.Of<IProjectileCollisionDetector>(), null], "policy", "objects", "motion", "ships", "detector");
        storage.VerifyNoOtherCalls();
    }

    [Fact]
    public void A_Meteor_Collides_Only_With_Operational_Ships_That_Have_A_Valid_Path()
    {
        var region = ExtensionDependencyBranchTests.CreateLib("MeteorRegion", [-4, 4, 0, 1, 2]);
        var policy = ExtensionDependencyBranchTests.CreateLib("MeteorSpawnPolicy", [TimeSpan.FromSeconds(2), 2, 2, region]);
        var storage = new Mock<IGameItemStorage>(MockBehavior.Strict);
        var objects = ExtensionDependencyBranchTests.CreateLib("MeteorObjects",
            [policy, storage.Object, (Action<string, IReadOnlyDictionary<string, object>>)((_, _) => { })]);
        var motion = ExtensionDependencyBranchTests.CreateLib("MeteorMotion", [region, (Action<IGameItem, Vector, Vector>)((_, _, _) => { })]);
        var mine = Item("Meteor", new Vector(0, 0));
        var swept = Item("Ship", null);
        var stationary = Item("Ship", new Vector(2, 0));
        var invalid = Item("Ship", new Vector(3));
        var disabled = Item("Ship", new Vector(1, 0), destroyed: true);
        var items = new IGameItem[] { mine, swept, stationary, invalid, disabled };
        var sweptPath = new MovementSegment(new Vector(-1, 0), new Vector(1, 0));
        var frame = Assert.IsType<WorldCollisionFrame>(ExtensionDependencyBranchTests.CreateLib("WorldCollisionFrame",
            [items, new Dictionary<IGameItem, MovementSegment> { [swept] = sweptPath }]));
        var detector = new Mock<IProjectileCollisionDetector>();
        detector.Setup(value => value.FirstHit(It.IsAny<MovementSegment>(), It.IsAny<IEnumerable<(IGameItem, MovementSegment)>>()))
            .Returns((MovementSegment path, IEnumerable<(IGameItem, MovementSegment)> candidates) =>
            {
                Assert.Equal(new MovementSegment(new Vector(0, 0), new Vector(0, 0)), path);
                var byItem = candidates.ToDictionary(candidate => candidate.Item1, candidate => candidate.Item2);
                Assert.Equal(2, byItem.Count);
                Assert.Equal(sweptPath, byItem[swept]);
                Assert.Equal(new MovementSegment(new Vector(2, 0), new Vector(2, 0)), byItem[stationary]);
                return null;
            });
        var classifier = Mock.Of<IBattleShipClassifier>(value => value.IsShip(It.IsAny<IGameItem>()) == true);
        var rule = Assert.IsAssignableFrom<IBattleTickRule>(ExtensionDependencyBranchTests.CreateLib("MeteorField",
            [policy, objects, motion, classifier, detector.Object, null]));

        rule.Collide(frame);
        detector.Verify(value => value.FirstHit(It.IsAny<MovementSegment>(), It.IsAny<IEnumerable<(IGameItem, MovementSegment)>>()), Times.Once);
        storage.VerifyNoOtherCalls();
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
