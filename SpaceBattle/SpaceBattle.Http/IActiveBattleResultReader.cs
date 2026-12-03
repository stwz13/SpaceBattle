using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public interface IActiveBattleResultReader
{
    Task<BattleProgress?> ReadProgress(IManagedGameHost host);
    Task<BattleOutcome?> ReadOutcome(IManagedGameHost host);
}
