namespace SpaceBattle.Lib;

public sealed class SequentialProjectileHitOrder : IProjectileHitOrder
{
    public IEnumerable<ProjectileHit> Order(IEnumerable<ProjectileHit> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        return candidates;
    }
}
