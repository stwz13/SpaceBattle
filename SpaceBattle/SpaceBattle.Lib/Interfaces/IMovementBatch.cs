namespace SpaceBattle.Lib;

/// <summary>Collects movement until the collision phase consumes the pending paths.</summary>
public interface IMovementBatch
{
    bool HasPath(IGameItem item);
    bool CanRecord(IGameItem item);
    void Record(IGameItem item, MovementSegment segment, ITransactionUndo? undo);
    IEnumerable<(IGameItem Item, MovementSegment Segment)> Pending { get; }
    IEnumerable<WorldCollisionFrame> CreateFrames(IReadOnlyCollection<IGameItem> items);
}
