namespace SpaceBattle.Lib;

public sealed class WorldMovementSegments
{
    private static readonly IEqualityComparer<IGameItem> Identity = ReferenceEqualityComparer.Instance;
    private Dictionary<IGameItem, List<MovementSegment>> _pending = new(ReferenceEqualityComparer.Instance);

    public void Record(IGameItem item, Vector start, Vector end)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(start);
        ArgumentNullException.ThrowIfNull(end);
        Record(item, new MovementSegment(start, end));
    }

    internal bool HasPath(IGameItem item) => _pending.ContainsKey(item);

    internal void Record(IGameItem item, MovementSegment segment, ITransactionUndo? undo = null)
    {
        var paths = _pending;
        var segments = paths.GetValueOrDefault(item) ?? [];
        undo?.Record(() =>
        {
            segments.RemoveAt(segments.Count - 1);
            if (segments.Count == 0)
                paths.Remove(item);
        });
        paths[item] = segments;
        segments.Add(segment);
    }

    internal IReadOnlyDictionary<IGameItem, List<MovementSegment>> Pending => _pending;

    internal IEnumerable<WorldCollisionFrame> TakeFrames(IReadOnlyCollection<IGameItem> items)
    {
        var paths = _pending;
        _pending = new(Identity);
        var substeps = paths.Values.Select(path => path.Count).DefaultIfEmpty(1).Max();
        foreach (var index in Enumerable.Range(0, substeps))
        {
            var positions = paths.ToDictionary(entry => entry.Key,
                entry => index < entry.Value.Count ? entry.Value[index] : entry.Value[^1].AtEnd(), Identity);
            yield return new WorldCollisionFrame(items, positions);
        }
    }
}
