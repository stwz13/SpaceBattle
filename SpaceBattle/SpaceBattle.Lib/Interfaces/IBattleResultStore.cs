namespace SpaceBattle.Lib;

public interface IBattleResultStore : IBattleResultReader
{
    void Save(string gameId, BattleOutcome result);
}
