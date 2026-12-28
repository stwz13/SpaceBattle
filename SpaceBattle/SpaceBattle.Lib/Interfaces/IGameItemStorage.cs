namespace SpaceBattle.Lib;

public interface IGameItemStorage : IGameItemInsertion
{
    IGameItem Get(string id);
    bool Remove(string id);
    IReadOnlyCollection<IGameItem> GetSnapshot();
}
