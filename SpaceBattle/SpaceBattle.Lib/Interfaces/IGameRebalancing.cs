namespace SpaceBattle.Lib;

public interface IGameRebalancing
{
    Task<IServerThread> AddThread();
    Task Rebalance();
}
public partial interface IGameRuntime { IGameRebalancing? Rebalancing { get; } }
public partial interface IManagedGameHost
{
    void Relocate(IManagedGameHost replacement);

    Task RelocateAsync(IManagedGameHost replacement)
    {
        Relocate(replacement);
        return Task.CompletedTask;
    }
}
