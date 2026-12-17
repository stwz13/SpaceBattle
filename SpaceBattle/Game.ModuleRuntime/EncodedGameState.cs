using SpaceBattle.Contracts;

namespace SpaceBattle.Modules;

public sealed class EncodedGameState<T>(IEncodedState<T> target, IGameDataCodec codec) : IDataGameState<T>
    where T : class
{
    public void Command<TArgs>(string name, Action<T, string, TArgs> execute) where TArgs : notnull
    {
        ArgumentNullException.ThrowIfNull(execute);
        target.Command(name, (state, player, text) => execute(state, player, codec.Read<TArgs>(text)));
    }

    public void Project<TView>(Func<T, string, TView> read) where TView : class
    {
        ArgumentNullException.ThrowIfNull(read);
        target.Project((state, player) => codec.Write(read(state, player)));
    }

    public void Snapshot<TData>(string section, Func<T, TData> save, Action<T, TData> restore) where TData : notnull
    {
        ArgumentNullException.ThrowIfNull(save);
        ArgumentNullException.ThrowIfNull(restore);
        target.Snapshot(section, state => codec.Write(save(state)),
            (state, text) => restore(state, codec.Read<TData>(text)));
    }
}
