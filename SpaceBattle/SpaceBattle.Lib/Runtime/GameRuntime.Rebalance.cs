namespace SpaceBattle.Lib;

public sealed partial class GameRuntime
{
    internal IGameRebalanceService? Rebalancing { get; set; }
    internal Func<string, IServerThread> Route { get; set; } = null!;
    public Task<IServerThread> AddThread() => Require(Rebalancing, nameof(AddThread)).AddThread();
    public Task Rebalance() => Require(Rebalancing, nameof(Rebalance)).Rebalance();
}
