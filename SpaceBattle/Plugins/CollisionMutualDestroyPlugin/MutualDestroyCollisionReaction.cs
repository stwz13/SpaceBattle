using Platform.Runtime;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

internal sealed class MutualDestroyCollisionReaction : ICollisionReaction
{
    private readonly IBattleShipClassifier _ships;
    private readonly Func<ITransactionUndo?> _undo;

    public MutualDestroyCollisionReaction(IBattleShipClassifier ships, Func<ITransactionUndo?> undo)
    {
        ArgumentNullException.ThrowIfNull(ships);
        ArgumentNullException.ThrowIfNull(undo);
        _ships = ships;
        _undo = undo;
    }

    public ICommand? Select(IGameItem source, IGameItem target)
    {
        if (!_ships.IsShip(source) || !_ships.IsShip(target)) return null;

        var undo = _undo();
        return new MacroCommand([Destroy(source, undo), Destroy(target, undo)]);
    }

    private static ICommand Destroy(IGameItem ship, ITransactionUndo? undo) =>
        CollisionPropertyWrite.Prepare(ship, nameof(IDestructible.Destroyed),
            BattleItemProperties.IsDestroyed(ship), true, undo);
}
