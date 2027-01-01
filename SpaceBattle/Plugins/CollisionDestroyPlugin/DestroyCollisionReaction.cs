using Platform.Runtime;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

internal sealed class DestroyCollisionReaction : ICollisionReaction
{
    private readonly Func<ITransactionUndo?> _undo;

    public DestroyCollisionReaction(Func<ITransactionUndo?> undo)
    {
        ArgumentNullException.ThrowIfNull(undo);
        _undo = undo;
    }

    public ICommand Select(IGameItem source, IGameItem target) =>
        CollisionPropertyWrite.Prepare(target, nameof(IDestructible.Destroyed),
            BattleItemProperties.IsDestroyed(target), true, _undo());
}
