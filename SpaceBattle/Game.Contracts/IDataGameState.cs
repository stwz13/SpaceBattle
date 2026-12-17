namespace SpaceBattle.Contracts;

public interface IDataGameState<T> where T : class
{
    void Command<TArgs>(string name, Action<T, string, TArgs> execute) where TArgs : notnull;
    void Project<TView>(Func<T, string, TView> read) where TView : class;
    void Snapshot<TData>(string section, Func<T, TData> save, Action<T, TData> restore) where TData : notnull;
}
