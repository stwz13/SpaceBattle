using SpaceBattle.Contracts;

namespace SpaceBattle.Modules;

internal sealed class JsonModuleBuilder(IGameModuleBuilder target) : IDataGameBuilder, IGameCapabilities
{
    public T? Find<T>() where T : class, IGameCapability => target as T;

    public void OwnedItem(string kind, string id, Func<IReadOnlyList<string>, string> owner) =>
        target.OwnedItem(kind, id, owner);

    public IDataGameState<T> State<T>(string name, Func<T> create) where T : class =>
        new EncodedGameState<T>(new JsonStatePort<T>(target.State(name, create)), new JsonGameDataCodec());
}
