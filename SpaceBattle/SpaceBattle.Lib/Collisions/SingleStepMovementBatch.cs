namespace SpaceBattle.Lib;

internal sealed class SingleStepMovementBatch : IMovementBatch
{
    private readonly Dictionary<IGameItem, MovementSegment> _paths = new(ReferenceEqualityComparer.Instance);

    public bool HasPath(IGameItem item) => _paths.ContainsKey(item);
    public bool CanRecord(IGameItem item) => !HasPath(item);

    public void Record(IGameItem item, MovementSegment segment, ITransactionUndo? undo)
    {
        _paths.Add(item, segment);
        undo?.Record(() => _paths.Remove(item));
    }

    public IEnumerable<(IGameItem Item, MovementSegment Segment)> Pending =>
        _paths.Select(entry => (entry.Key, entry.Value));

    public IEnumerable<WorldCollisionFrame> CreateFrames(IReadOnlyCollection<IGameItem> items)
    {
        yield return new WorldCollisionFrame(items, _paths);
    }
}
