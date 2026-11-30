namespace SpaceBattle.Lib;

internal interface IBattleCompletion
{
    void Schedule(IManagedGameHost host, BattleOutcome result);
}
