namespace SpaceBattle.Lib;

public sealed partial class GameRuntime
{
    internal IGameRebalanceService? Rebalancing { get; set; }
    public Task<IServerThread> AddThread() => Require(Rebalancing, nameof(AddThread)).AddThread();
    public Task Rebalance() => Require(Rebalancing, nameof(Rebalance)).Rebalance();
}
