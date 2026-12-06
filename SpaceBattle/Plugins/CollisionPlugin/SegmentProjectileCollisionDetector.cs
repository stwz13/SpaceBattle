namespace SpaceBattle.Lib;

public sealed class SegmentProjectileCollisionDetector : IProjectileCollisionDetector
{
    private readonly GeneratedCollisionCatalog _catalog;

    public SegmentProjectileCollisionDetector() : this(GeneratedCollisionCatalog.Default) { }

    internal SegmentProjectileCollisionDetector(GeneratedCollisionCatalog catalog) =>
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));

    public (long X, long Y) SweepPadding => _catalog.SweepPadding;

    public IGameItem? FirstHit(MovementSegment projectile, IEnumerable<(IGameItem Item, MovementSegment Path)> targets) =>
        FindContacts(projectile, targets).Select(contact => contact.Target).FirstOrDefault();

    public IEnumerable<ProjectileContact> FindContacts(
        MovementSegment projectile, IEnumerable<(IGameItem Item, MovementSegment Path)> targets) =>
        Contacts(targets, (target, path) => _catalog.FirstContact(0, projectile, target, path));

    public IEnumerable<ProjectileContact> FindContacts(IGameItem source, MovementSegment path,
        IEnumerable<(IGameItem Item, MovementSegment Path)> targets) =>
        Contacts(targets, (target, targetPath) => _catalog.FirstContact(source, path, target, targetPath));

    private static IEnumerable<ProjectileContact> Contacts(IEnumerable<(IGameItem Item, MovementSegment Path)> targets,
        Func<IGameItem, MovementSegment, decimal?> firstContact)
    {
        ArgumentNullException.ThrowIfNull(targets);
        return targets.Select(target => (target.Item, Time: firstContact(target.Item, target.Path)))
            .Where(contact => contact.Time.HasValue)
            .Select(contact => new ProjectileContact(contact.Item, contact.Time!.Value))
            .OrderBy(contact => contact.Time);
    }
}
