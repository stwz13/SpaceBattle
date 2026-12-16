using SpaceBattle.Lib;

namespace SpaceBattle.Plugins.ObjectPooling;

/// <summary>Returns the backing item only when its removal succeeds, including transaction rollback.</summary>
public sealed class ReturningGameItemStorage(IGameItemStorage inner) : IGameItemStorage
{
    private readonly IGameItemStorage _inner = inner ?? throw new ArgumentNullException(nameof(inner));

    public void Add(string id, IGameItem item) => _inner.Add(id, item);
    public IGameItem Get(string id) => _inner.Get(id);
    public IReadOnlyCollection<IGameItem> GetSnapshot() => _inner.GetSnapshot();

    public bool Remove(string id)
    {
        IGameItem item;
        try { item = _inner.Get(id); }
        catch (KeyNotFoundException) { return false; }

        if (!_inner.Remove(id)) return false;
        if (item is GameItemPool.Rental rental) rental.Release();
        return true;
    }
}
