using Platform.Runtime;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

internal sealed class KnockbackCollisionReaction : ICollisionReaction
{
    private readonly Func<ITransactionUndo?> _undo;
    private readonly Func<IGameItem, Vector?> _velocity;

    public KnockbackCollisionReaction(Func<ITransactionUndo?> undo, Func<IGameItem, Vector?> velocity)
    {
        ArgumentNullException.ThrowIfNull(undo);
        ArgumentNullException.ThrowIfNull(velocity);
        _undo = undo;
        _velocity = velocity;
    }

    public ICommand? Select(IGameItem source, IGameItem target)
    {
        var velocity = _velocity(source);
        var position = BattleItemProperties.Read<Vector>(target, nameof(IMoving.Position));
        if (velocity is null || position is null || velocity.Dim != position.Dim) return null;

        var destination = new Vector(position.Coordinates.Zip(velocity.Coordinates, Shift).ToArray());
        return CollisionPropertyWrite.Prepare(target, nameof(IMoving.Position), position, destination, _undo());
    }

    private static int Shift(int coordinate, int speed) =>
        (int)Math.Clamp((long)coordinate + Math.Sign(speed), int.MinValue, int.MaxValue);
}
