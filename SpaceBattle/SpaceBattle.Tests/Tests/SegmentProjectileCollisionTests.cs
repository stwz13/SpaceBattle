using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class SegmentProjectileCollisionTests
{
    [Fact]
    public void Configured_Kind_Can_Take_The_Ship_Role()
    {
        IBattleShipClassifier classifier = new BattleShipKindClassifier(["Fighter"]);
        var item = new GameItem(new Dictionary<string, object> { ["Kind"] = "Fighter" });
        Assert.True(classifier.IsShip(item));
        Assert.False(classifier.IsShip(new GameItem(new Dictionary<string, object> { ["Kind"] = "Projectile" })));
    }

    [Fact]
    public void The_Collision_Assembly_Does_Not_Reference_Entity_Plugins()
    {
        var collisionAssembly = typeof(SegmentProjectileCollisionDetector).Assembly;
        var mechanicAssemblies = new[] { "BattleRulesPlugin", "ShootingPlugin", "MeteorsPlugin", "DamagePlugin" };
        Assert.DoesNotContain(collisionAssembly.GetReferencedAssemblies(),
            reference => mechanicAssemblies.Contains(reference.Name));
    }

    [Fact]
    public void Point_Contacts_Work_Across_The_Full_Coordinate_Range()
    {
        IProjectileCollisionDetector detector = new SegmentProjectileCollisionDetector();
        var target = Item();
        var projectile = Path(int.MinValue, 0, int.MaxValue, 0);
        var opposing = Path(int.MaxValue, 0, int.MinValue, 0);

        Assert.Equal(new ProjectileContact(target, 0.5m), Assert.Single(detector.FindContacts(projectile, [(target, opposing)])));
    }

    [Fact]
    public void Detector_Chooses_The_Earliest_Contact_Using_Both_Paths()
    {
        IProjectileCollisionDetector detector = new SegmentProjectileCollisionDetector();
        var earlier = Item();
        var later = Item();
        var differentTime = Item();
        var missed = Item();

        Assert.Same(earlier, detector.FirstHit(Path(0, 0, 10, 0), [
            (later, Path(7, 0, 7, 0)),
            (differentTime, Path(3, 5, 3, 0)),
            (missed, Path(2, 1, 2, 1)),
            (earlier, Path(8, 0, 0, 0))
        ]));
        Assert.Null(detector.FirstHit(Path(0, 0, 10, 0), [(differentTime, Path(3, 5, 3, 0))]));
    }

    [Fact]
    public void Detector_Handles_Vertical_Reversed_And_Stationary_Paths()
    {
        IProjectileCollisionDetector detector = new SegmentProjectileCollisionDetector();
        var target = Item();
        Assert.Same(target, detector.FirstHit(Path(0, 10, 0, 0), [(target, Path(0, 2, 0, 2))]));
        Assert.Null(detector.FirstHit(Path(0, 0, 0, 0), [(target, Path(0, 2, 0, 2))]));
        Assert.Same(target, detector.FirstHit(Path(0, 0, 0, 0), [(target, Path(0, 0, 0, 0))]));
        Assert.Same(target, detector.FirstHit(Path(0, 0, 10, 0), [(target, Path(10, 0, 10, 0))]));
    }

    [Fact]
    public void Detector_Reports_Contact_Times_And_Preserves_Target_Order_On_Ties()
    {
        IProjectileCollisionDetector detector = new SegmentProjectileCollisionDetector();
        var start = Item();
        var firstMiddle = Item();
        var secondMiddle = Item();
        var end = Item();

        var contacts = detector.FindContacts(Path(0, 0, 10, 0), [
            (firstMiddle, Path(5, 0, 5, 0)),
            (end, Path(10, 0, 10, 0)),
            (secondMiddle, Path(5, 0, 5, 0)),
            (start, Path(0, 0, 0, 0))
        ]);

        Assert.Equal(new[]
        {
            new ProjectileContact(start, 0m),
            new ProjectileContact(firstMiddle, 0.5m),
            new ProjectileContact(secondMiddle, 0.5m),
            new ProjectileContact(end, 1m)
        }, contacts);
    }

    private static MovementSegment Path(int startX, int startY, int endX, int endY) =>
        new(new Vector(startX, startY), new Vector(endX, endY));

    private static GameItem Item() => new(new Dictionary<string, object>());
}
