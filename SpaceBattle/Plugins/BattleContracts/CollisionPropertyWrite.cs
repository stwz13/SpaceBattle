using Platform.Runtime;

namespace SpaceBattle.Lib;

/// <summary>Prepares a collision effect whose property write participates in the contact transaction.</summary>
public static class CollisionPropertyWrite
{
    public static ICommand Prepare(IGameItem target, string property, object previous, object value, ITransactionUndo? undo)
    {
        var write = new SetPropertyCommand(target, property, value);
        return new CallbackCommand(() =>
        {
            undo?.Record(() => target.SetProperty(property, previous));
            write.Execute();
        });
    }
}
