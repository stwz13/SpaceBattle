using SpaceBattle.Contracts;
using SpaceBattle.Lib;

namespace SpaceBattle.Modules;

public sealed class GameModuleSource<TModule> : IGamePluginSource where TModule : IGameModule, new()
{
    public IEnumerable<IGamePlugin> Create() => [new GameModuleAdapter(new TModule())];
}
