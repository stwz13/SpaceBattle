namespace SpaceBattle.Lib;

public interface IProjectileCollisionDetector
{
    /// <summary>Finds contacts in time order, preserving target order on ties.</summary>
    IEnumerable<ProjectileContact> FindContacts(
        MovementSegment projectile, IEnumerable<(IGameItem Item, MovementSegment Path)> targets);

    /// <summary>Returns the first target to touch the projectile within the shared tick interval.</summary>
    IGameItem? FirstHit(MovementSegment projectile, IEnumerable<(IGameItem Item, MovementSegment Path)> targets);
}
