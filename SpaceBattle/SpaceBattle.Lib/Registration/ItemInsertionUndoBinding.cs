namespace SpaceBattle.Lib;

internal sealed class ItemInsertionUndoBinding
{
    private Func<ITransactionUndo?>? _resolve;

    public void Enable(Func<ITransactionUndo?> resolve) => _resolve = resolve;
    public ITransactionUndo? Resolve() => _resolve?.Invoke();
}
