using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

internal sealed class BattleModuleTestAdapter(Func<BattleModuleContext, BattleModuleHooks> install) : IBattleModule
{
    public BattleModuleHooks Install(BattleModuleContext context) => install(context);
}
