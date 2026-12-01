namespace SpaceBattle.Lib;

internal sealed class CheckProjectileHitsCommand(
    WorldCollisionFrame frame,
    Func<IGameItem, bool> isProjectile,
    IBattleShipClassifier ships,
    IProjectileCollisionDetector detector,
    IProjectileHitOrder order,
    Func<IGameItem, IGameItem, ICommand> hit) : ICommand
{
    public void Execute()
    {
        var attempted = new HashSet<IGameItem>(ReferenceEqualityComparer.Instance);
        foreach (var candidate in order.Order(Detect()))
        {
            if (isProjectile(candidate.Projectile) && IsOpponent(candidate.Projectile, candidate.Target) &&
                attempted.Add(candidate.Projectile))
                hit(candidate.Projectile, candidate.Target).Execute();
        }
    }

    private IEnumerable<ProjectileHit> Detect()
    {
        var targets = frame.Items.Where(ships.IsShip).ToArray();
        foreach (var projectile in frame.Items.Where(isProjectile))
        {
            if (!frame.TryGetMovement(projectile, out var path))
                continue;

            var opponents = targets.Where(ship => IsOpponent(projectile, ship) &&
                    (frame.TryGetMovement(ship, out _) || BattleItemProperties.Read<Vector>(ship, "Position") is { Dim: 2 }))
                .Select(ship => (ship, frame.PathFor(ship)));
            foreach (var contact in detector.FindContacts(path, opponents))
                yield return new ProjectileHit(projectile, contact.Target, contact.Time);
        }
    }

    private static bool IsOpponent(IGameItem projectile, IGameItem ship) =>
        !ReferenceEquals(ship, projectile) && !BattleItemProperties.IsDestroyed(ship) &&
        BattleItemProperties.Read<string>(ship, "Owner") is string owner &&
        owner != BattleItemProperties.Read<string>(projectile, "Owner");
}
