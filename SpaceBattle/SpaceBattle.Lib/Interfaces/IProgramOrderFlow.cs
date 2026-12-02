namespace SpaceBattle.Lib;

public interface IProgramOrderFlow
{
    Task<ProgramOrder?> ReadOrder(PlayerIdentity player, CancellationToken cancellationToken);
    bool Dispatch(PlayerIdentity player, ProgramOrder? order);
}
