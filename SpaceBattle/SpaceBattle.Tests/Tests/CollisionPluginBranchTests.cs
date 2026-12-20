using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class CollisionPluginBranchTests
{
    [Fact]
    public void The_Frame_Detector_Skips_Targets_Without_A_Usable_Path()
    {
        var source = Item(new Vector(0, 0));
        var target = Item(new Vector(1));
        var frame = new WorldCollisionFrame([source, target], new Dictionary<IGameItem, MovementSegment>
        {
            [source] = new(new Vector(0, 0), new Vector(2, 0))
        });
        var detector = new Mock<IProjectileCollisionDetector>(MockBehavior.Strict);

        Assert.Empty(new IndexedFrameCollisionDetector(detector.Object).FindContacts(
            frame, item => item == source, item => item == target, (_, _) => true));
        detector.VerifyNoOtherCalls();
    }

    [Fact]
    public void The_Frame_Detector_Uses_Moving_Targets_With_Stationary_Sources()
    {
        var source = Item(new Vector(0, 0));
        var target = Item(new Vector(1, 0));
        var start = new Vector(0, 0);
        var targetPath = new MovementSegment(new Vector(1, 0), start);
        var frame = new WorldCollisionFrame([source, target],
            new Dictionary<IGameItem, MovementSegment> { [target] = targetPath });
        var detector = new Mock<IProjectileCollisionDetector>();
        detector.Setup(value => value.FindContacts(source, new MovementSegment(start, start),
            It.IsAny<IEnumerable<(IGameItem, MovementSegment)>>()))
            .Returns((IGameItem _, MovementSegment _, IEnumerable<(IGameItem, MovementSegment)> candidates) =>
            {
                Assert.Equal((target, targetPath), Assert.Single(candidates));
                return [new ProjectileContact(target, 1)];
            });

        var contact = Assert.Single(new IndexedFrameCollisionDetector(detector.Object).FindContacts(
            frame, item => item == source, item => item == target, (_, _) => true));
        Assert.Same(source, contact.Source);
        Assert.Same(target, contact.Target);
    }

    [Fact]
    public void Collision_Detectors_Require_Their_Dependencies()
    {
        Assert.Throws<ArgumentNullException>("detector", () => new IndexedFrameCollisionDetector(null!));
        Assert.Throws<ArgumentNullException>("catalog", () => new SegmentProjectileCollisionDetector(null!));
    }

    private static IGameItem Item(Vector position)
    {
        var item = new TestGameItem();
        item.SetProperty("Position", position);
        return item;
    }
}
