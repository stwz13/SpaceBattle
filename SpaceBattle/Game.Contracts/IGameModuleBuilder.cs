namespace SpaceBattle.Contracts;

public interface IGameModuleBuilder
{
    void OwnedItem(string kind, string id, Func<IReadOnlyList<string>, string> owner);
    IGameStateBuilder<T> State<T>(string name, Func<T> create) where T : class;
}
