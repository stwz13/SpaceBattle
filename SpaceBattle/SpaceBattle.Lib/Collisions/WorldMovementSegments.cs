namespace SpaceBattle.Lib;

/// <summary>Stores the paths used by the standard single-step collision phase.</summary>
public sealed class WorldMovementSegments
{
    private Dictionary<IGameItem, MovementSegment> _paths = new(ReferenceEqualityComparer.Instance);

    public void Record(IGameItem item, Vector start, Vector end)
    {
        ArgumentNullException.ThrowIfNull(item);
        Record(item, new MovementSegment(start, end));
    }

    internal bool HasPath(IGameItem item) => _paths.ContainsKey(item);

    internal void EnsureCanRecord(IGameItem item)
    {
        if (HasPath(item))
            throw new InvalidOperationException("The object's movement limit for this tick has been reached.");
    }

    internal void Record(IGameItem item, MovementSegment segment, ITransactionUndo? undo = null)
    {
        EnsureCanRecord(item);
        var paths = _paths;
        paths.Add(item, segment);
        undo?.Record(() => paths.Remove(item));
    }

    internal IEnumerable<(IGameItem Item, MovementSegment Segment)> Pending =>
        _paths.Select(entry => (entry.Key, entry.Value));

    internal WorldCollisionFrame TakeFrame(IReadOnlyCollection<IGameItem> items)
    {
        var frame = new WorldCollisionFrame(items, _paths);
        _paths = new Dictionary<IGameItem, MovementSegment>(ReferenceEqualityComparer.Instance);
        return frame;
    }

    internal void Restore(IReadOnlyCollection<(IGameItem Item, MovementSegment Segment)> paths)
    {
        if (paths.Count == 0) return;
        var restored = new Dictionary<IGameItem, MovementSegment>(ReferenceEqualityComparer.Instance);
        foreach (var (item, segment) in paths)
        {
            if (!restored.TryAdd(item, segment))
                throw new FormatException("The standard movement snapshot permits one pending path per item.");
        }
        _paths = restored;
    }
}
