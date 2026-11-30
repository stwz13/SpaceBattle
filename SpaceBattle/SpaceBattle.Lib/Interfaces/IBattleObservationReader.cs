namespace SpaceBattle.Lib;

public interface IBattleObservationReader
{
    Task<BattleObservation?> Read(string gameId, CancellationToken cancellationToken);
}
