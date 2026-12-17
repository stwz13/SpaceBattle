using SpaceBattle.Contracts;
using SpaceBattle.Lib;

namespace SpaceBattle.Modules;

internal sealed class GameModuleAdapter(IGameModule module) : IGamePlugin
{
    public void Configure(IGamePluginRegistration registration) => module.Configure(new GameModuleBuilder(registration));
}
