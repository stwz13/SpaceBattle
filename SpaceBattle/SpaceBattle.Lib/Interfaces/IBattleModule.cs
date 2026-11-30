namespace SpaceBattle.Lib;

/// <summary>Creates the hooks and private state of a module for one battle.</summary>
public interface IBattleModule
{
    BattleModuleHooks Install(BattleModuleContext context);
}
