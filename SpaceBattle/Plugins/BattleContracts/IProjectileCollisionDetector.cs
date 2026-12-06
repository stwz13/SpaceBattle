namespace SpaceBattle.Lib;

public interface IProjectileCollisionDetector
{
    (long X, long Y) SweepPadding => default;

    IEnumerable<ProjectileContact> FindContacts(IGameItem source, MovementSegment path,
        IEnumerable<(IGameItem Item, MovementSegment Path)> targets) => FindContacts(path, targets);

    IGameItem? FirstHit(IGameItem source, MovementSegment path,
        IEnumerable<(IGameItem Item, MovementSegment Path)> targets) =>
        FindContacts(source, path, targets).Select(contact => contact.Target).FirstOrDefault();

    /// <summary>Finds contacts in time order, preserving target order on ties.</summary>
    IEnumerable<ProjectileContact> FindContacts(
        MovementSegment projectile, IEnumerable<(IGameItem Item, MovementSegment Path)> targets);

    /// <summary>Returns the first target to touch the projectile within the shared tick interval.</summary>
    IGameItem? FirstHit(MovementSegment projectile, IEnumerable<(IGameItem Item, MovementSegment Path)> targets);
}
