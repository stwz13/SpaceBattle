namespace SpaceBattle.Lib;

/// <summary>Keeps the selected batch through the interval that ends with the next collision check.</summary>
public sealed class WorldMovementSegments
{
    private readonly Func<IMovementBatch> _createBatch;
    private IMovementBatch? _batch;

    public WorldMovementSegments() : this(() => new SingleStepMovementBatch()) { }

    internal WorldMovementSegments(Func<IMovementBatch> createBatch) =>
        _createBatch = createBatch ?? throw new ArgumentNullException(nameof(createBatch));

    public void Record(IGameItem item, Vector start, Vector end)
    {
        ArgumentNullException.ThrowIfNull(item);
        Record(item, new MovementSegment(start, end));
    }

    internal bool HasPath(IGameItem item) => _batch?.HasPath(item) == true;

    internal void EnsureCanRecord(IGameItem item) => EnsureCanRecord(_batch ??= _createBatch(), item);

    internal void Record(IGameItem item, MovementSegment segment, ITransactionUndo? undo = null)
    {
        var batch = _batch ??= _createBatch();
        EnsureCanRecord(batch, item);
        batch.Record(item, segment, undo);
    }

    internal IEnumerable<(IGameItem Item, MovementSegment Segment)> Pending => _batch?.Pending ?? [];

    internal IEnumerable<WorldCollisionFrame> TakeFrames(IReadOnlyCollection<IGameItem> items)
    {
        var batch = _batch ?? _createBatch();
        _batch = null;
        return batch.CreateFrames(items);
    }

    internal void Restore(IReadOnlyCollection<(IGameItem Item, MovementSegment Segment)> paths)
    {
        if (paths.Count == 0) return;
        var batch = _createBatch();
        foreach (var (item, segment) in paths)
        {
            if (!batch.CanRecord(item))
                throw new FormatException("The saved movement requires a plugin that supports its pending paths.");
            batch.Record(item, segment, null);
        }
        _batch = batch;
    }

    private static void EnsureCanRecord(IMovementBatch batch, IGameItem item)
    {
        if (!batch.CanRecord(item))
            throw new InvalidOperationException("The object's movement limit for this tick has been reached.");
    }
}
