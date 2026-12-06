namespace SpaceBattle.Lib;

internal sealed class IndexedFrameCollisionDetector(IProjectileCollisionDetector detector) : IFrameCollisionDetector
{
    private readonly IProjectileCollisionDetector _detector = detector ?? throw new ArgumentNullException(nameof(detector));

    public IEnumerable<FrameCollisionContact> FindContacts(WorldCollisionFrame frame,
        Func<IGameItem, bool> isSource, Func<IGameItem, bool> isTarget, Func<IGameItem, IGameItem, bool> canContact)
    {
        var sources = Paths(frame, frame.Items.Where(isSource)).ToArray();
        if (sources.Length == 0) yield break;

        var targets = Paths(frame, frame.Items.Where(isTarget)).ToArray();
        if (targets.Length == 0 || (!targets.Any(path => path.Moves) && !sources.Any(path => path.Moves)))
            yield break;

        var index = new CollisionCandidateIndex(targets, sources, _detector.SweepPadding);
        foreach (var source in sources)
        {
            if (!isSource(source.Item)) continue;
            var candidates = index.Find(source)
                .Where(target => canContact(source.Item, target.Item))
                .Select(target => (target.Item, target.Segment));
            foreach (var contact in _detector.FindContacts(source.Item, source.Segment, candidates))
                yield return new FrameCollisionContact(source.Item, contact.Target, contact.Time);
        }
    }

    private static IEnumerable<CollisionPath> Paths(WorldCollisionFrame frame, IEnumerable<IGameItem> items)
    {
        foreach (var item in items)
        {
            if (frame.TryGetMovement(item, out var path))
                yield return new CollisionPath(item, path);
            else if (BattleItemProperties.Read<Vector>(item, nameof(IMoving.Position)) is { Dim: 2 } position)
                yield return new CollisionPath(item, new MovementSegment(position, position));
        }
    }
}
