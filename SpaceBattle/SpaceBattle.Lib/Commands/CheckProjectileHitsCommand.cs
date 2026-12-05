namespace SpaceBattle.Lib;

internal sealed class CheckProjectileHitsCommand(
    WorldCollisionFrame frame,
    Func<IGameItem, bool> isProjectile,
    IBattleShipClassifier ships,
    IProjectileCollisionDetector detector,
    IProjectileHitOrder order,
    Func<IGameItem, IGameItem, ICommand> hit,
    bool useSweptPointBounds) : ICommand
{
    public void Execute()
    {
        var attempted = new HashSet<IGameItem>(ReferenceEqualityComparer.Instance);
        foreach (var candidate in order.Order(useSweptPointBounds ? DetectIndexed() : DetectWithCustomDetector()))
        {
            if (isProjectile(candidate.Projectile) && IsOpponent(candidate.Projectile, candidate.Target) &&
                attempted.Add(candidate.Projectile))
                hit(candidate.Projectile, candidate.Target).Execute();
        }
    }

    private IEnumerable<ProjectileHit> DetectIndexed()
    {
        var projectiles = Paths(frame.Items.Where(isProjectile)).ToArray();
        if (projectiles.Length == 0) yield break;

        var targets = Paths(frame.Items.Where(ships.IsShip)).ToArray();
        if (targets.Length == 0 || (!targets.Any(path => path.Moves) && !projectiles.Any(path => path.Moves)))
            yield break;

        var index = new CollisionCandidateIndex(targets, projectiles);
        foreach (var projectile in projectiles)
        {
            if (!isProjectile(projectile.Item)) continue;
            var opponents = index.Find(projectile)
                .Where(target => IsOpponent(projectile.Item, target.Item))
                .Select(target => (target.Item, target.Segment));
            foreach (var contact in Contacts(projectile.Item, projectile.Segment, opponents))
                yield return contact;
        }
    }

    private IEnumerable<CollisionPath> Paths(IEnumerable<IGameItem> items)
    {
        foreach (var item in items)
        {
            if (frame.TryGetMovement(item, out var path))
                yield return new CollisionPath(item, path);
            else if (BattleItemProperties.Read<Vector>(item, CollisionOffset.PositionProperty) is { Dim: 2 } position)
                yield return new CollisionPath(item, new MovementSegment(position, position));
        }
    }

    private IEnumerable<ProjectileHit> DetectWithCustomDetector()
    {
        var targets = frame.Items.Where(ships.IsShip).ToArray();
        foreach (var projectile in frame.Items.Where(isProjectile))
        {
            if (!frame.TryGetMovement(projectile, out var path))
                continue;

            var opponents = targets.Where(ship => IsOpponent(projectile, ship) &&
                    (frame.TryGetMovement(ship, out _) || BattleItemProperties.Read<Vector>(ship, "Position") is { Dim: 2 }))
                .Select(ship => (ship, frame.PathFor(ship)));
            foreach (var contact in Contacts(projectile, path, opponents))
                yield return contact;
        }
    }

    private IEnumerable<ProjectileHit> Contacts(IGameItem projectile, MovementSegment path,
        IEnumerable<(IGameItem Item, MovementSegment Path)> targets) =>
        detector.FindContacts(path, targets).Select(contact => new ProjectileHit(projectile, contact.Target, contact.Time));

    private static bool IsOpponent(IGameItem projectile, IGameItem ship) =>
        !ReferenceEquals(ship, projectile) && !BattleItemProperties.IsDestroyed(ship) &&
        BattleItemProperties.Read<string>(ship, "Owner") is string owner &&
        owner != BattleItemProperties.Read<string>(projectile, "Owner");
}
