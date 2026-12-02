namespace SpaceBattle.Lib;

public interface IProgramTurnReader
{
    Task<ProgramTurn> ReadTurn(PlayerIdentity player, CancellationToken cancellationToken);
}
