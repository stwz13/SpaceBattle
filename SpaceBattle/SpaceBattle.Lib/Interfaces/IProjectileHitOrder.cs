namespace SpaceBattle.Lib;

public interface IProjectileHitOrder
{
    /// <summary>Orders the supplied candidates for one frame without changing their contents.</summary>
    IEnumerable<ProjectileHit> Order(IEnumerable<ProjectileHit> candidates);
}
