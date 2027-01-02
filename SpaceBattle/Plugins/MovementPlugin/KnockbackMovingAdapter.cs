using Platform.Runtime;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

internal sealed class KnockbackMovingAdapter(IGameItem item, Vector offset, ITransactionUndo? undo) : IMoving
{
    public Vector Position
    {
        get => (Vector)item.GetProperty(nameof(Position));
        set => CollisionPropertyWrite.Prepare(item, nameof(Position), Position, value, undo).Execute();
    }

    // Bound the step at execution time, after any earlier effects on this recipient.
    public Vector Velocity => new(offset.Coordinates.Zip(Position.Coordinates, (step, current) =>
        (int)Math.Clamp(step, (long)int.MinValue - current, (long)int.MaxValue - current)).ToArray());
}
