namespace SpaceBattle.Lib;

internal sealed class TransactionalGameItemStorage(IGameItemStorage storage, Func<ITransactionUndo?> undo) : IGameItemStorage, IInsertionJournal
{
    private readonly IGameItemStorage _storage = storage ?? throw new ArgumentNullException(nameof(storage));
    private readonly Func<ITransactionUndo?> _undo = undo ?? throw new ArgumentNullException(nameof(undo));
    public bool RecordsInsertionsFor(ITransactionUndo transaction) =>
        transaction is not null && ReferenceEquals(_undo(), transaction);

    public void Add(string id, IGameItem item)
    {
        var journal = _undo();
        _storage.Add(id, item);
        journal?.Record(() => UndoInsertion(id, item));
    }

    public IGameItem Get(string id) => _storage.Get(id);
    public bool Remove(string id) => _storage.Remove(id);
    public IReadOnlyCollection<IGameItem> GetSnapshot() => _storage.GetSnapshot();

    private void UndoInsertion(string id, IGameItem item)
    {
        IGameItem existing;
        try { existing = _storage.Get(id); }
        catch (KeyNotFoundException) { return; }
        if (!ReferenceEquals(existing, item) || !_storage.Remove(id))
            throw new InvalidOperationException($"Item '{id}' could not be removed during rollback.");
    }
}
