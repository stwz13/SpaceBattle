namespace SpaceBattle.Contracts;

public interface IDataGameBuilder
{
    void OwnedItem(string kind, string id, Func<IReadOnlyList<string>, string> owner);
    IDataGameState<T> State<T>(string name, Func<T> create) where T : class;
}
