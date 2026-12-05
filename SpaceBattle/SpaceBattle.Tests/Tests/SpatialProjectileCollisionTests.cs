using Moq;
using SpaceBattle.Lib;
using Command = SpaceBattle.Lib.ICommand;

namespace SpaceBattle.Tests;

public sealed class SpatialProjectileCollisionTests
{
    [Fact]
    public void The_Stock_Pair_Search_Keeps_Crossings_And_Target_Order_And_Skips_Remote_Pairs()
    {
        var stationaryProjectile = Item("Projectile", "p1", -20, 0);
        var crossingProjectile = Item("Projectile", "p1", 60, 10);
        var movingShip = Item("Ship", "p2", -10, 0);
        var firstShip = Item("Ship", "p2", 0, 10);
        var secondShip = Item("Ship", "p2", 0, 10);
        var nearbyMiss = Item("Ship", "p2", 0, 11);
        var remote = Enumerable.Range(0, 512)
            .Select(index => Item("Ship", "p2", 1_000 + index, -1_000 - index));
        var items = new[] { stationaryProjectile, crossingProjectile, movingShip, firstShip, secondShip, nearbyMiss }
            .Concat(remote).ToArray();
        var frame = new WorldCollisionFrame(items, new Dictionary<IGameItem, MovementSegment>
        {
            [movingShip] = new(new Vector(-30, 0), new Vector(-10, 0)),
            [crossingProjectile] = new(new Vector(-60, 10), new Vector(60, 10)),
        });
        var detector = new Mock<IProjectileCollisionDetector>();
        var exact = new SegmentProjectileCollisionDetector();
        var pairs = new List<IGameItem[]>();
        detector.Setup(value => value.FindContacts(It.IsAny<MovementSegment>(),
                It.IsAny<IEnumerable<(IGameItem Item, MovementSegment Path)>>()))
            .Returns((MovementSegment projectile, IEnumerable<(IGameItem Item, MovementSegment Path)> targets) =>
            {
                var candidates = targets.ToArray();
                pairs.Add(candidates.Select(candidate => candidate.Item).ToArray());
                return exact.FindContacts(projectile, candidates);
            });
        var hits = new List<IGameItem>();
        Func<IGameItem, bool> isProjectile = item => ReferenceEquals(item, stationaryProjectile) || ReferenceEquals(item, crossingProjectile);
        Func<IGameItem, IGameItem, Command> hit = (_, target) => new CallbackCommand(() => hits.Add(target));
        var command = Assert.IsAssignableFrom<Command>(ExtensionDependencyBranchTests.CreateLib(typeof(SegmentProjectileCollisionDetector).Assembly, "CheckProjectileHitsCommand",
            [frame, isProjectile, new BattleShipKindClassifier(["Ship"]), detector.Object, new SequentialProjectileHitOrder(), hit, true]));

        command.Execute();

        Assert.Collection(pairs, candidates => Assert.Equal([movingShip], candidates),
            candidates => Assert.Equal([firstShip, secondShip], candidates));
        Assert.Equal([movingShip, firstShip], hits);
    }

    private static IGameItem Item(string kind, string owner, int x, int y) => new GameItem(new Dictionary<string, object>
    {
        ["Kind"] = kind,
        ["Owner"] = owner,
        ["Position"] = new Vector(x, y),
    });
}
