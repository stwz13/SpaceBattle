namespace SpaceBattle.Lib;

public interface IBattleResultReader
{
    BattleOutcome? Find(string gameId);
}
