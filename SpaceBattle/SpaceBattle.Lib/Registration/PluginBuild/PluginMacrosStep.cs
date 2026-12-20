using ICommand = Platform.Runtime.ICommand;
using App;

namespace SpaceBattle.Lib;

internal sealed class PluginMacrosStep(GamePluginMacroComposition macros,
    GamePluginPackage.GamePluginTick? tick, IGamePluginServices services) : IGamePluginBuildStep
{
    public void Apply(IReadOnlyList<GamePluginPackage> packages)
    {
        macros.Register((key, args) => Ioc.Resolve<ICommand>(key, args));
        if (tick is not null)
            RegisterIoCDependencyGameTicks.BindInputs(() => [tick.Macro.Key], () => tick.Arguments(services));
    }
}
