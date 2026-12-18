using SpaceBattle.Lib;

namespace SpaceBattle.Modules;

public sealed class GameExportAdapter<T>(int priority, Func<T, IGamePlugin> convert) : IGameExportAdapter
{
    public int Priority => priority;
    public bool Supports(Type type) => typeof(T).IsAssignableFrom(type);
    public IGamePlugin Create(Type type) => convert((T)Activator.CreateInstance(type)!);
}
