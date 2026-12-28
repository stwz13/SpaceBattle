namespace SpaceBattle.Lib;

public sealed partial class GameRuntime(IExecutionRuntime server, IManagedGameRegistry registry,
    IGameLifecycle games, IServerSnapshots snapshots) : IGameRuntime
{
    private readonly IManagedGameRegistry _registry = registry ?? throw new ArgumentNullException(nameof(registry));
    private readonly IGameLifecycle _games = games ?? throw new ArgumentNullException(nameof(games));
    private readonly IServerSnapshots _snapshots = snapshots ?? throw new ArgumentNullException(nameof(snapshots));

    public GameRuntime(IExecutionRuntime server, IManagedGameRegistry registry, IGameLifecycle games, IServerSnapshots snapshots,
        IGameTransferService transfers, IGameRebalanceService rebalancing, IThreadRemoval threadRemoval)
        : this(server, registry, games, snapshots)
    {
        Transfers = transfers ?? throw new ArgumentNullException(nameof(transfers));
        Rebalancing = rebalancing ?? throw new ArgumentNullException(nameof(rebalancing));
        ThreadRemoval = threadRemoval ?? throw new ArgumentNullException(nameof(threadRemoval));
    }

    public IExecutionRuntime Server { get; } = server ?? throw new ArgumentNullException(nameof(server));
    public IReadOnlyCollection<IManagedGameHost> Games => _registry.Games;
    public IGameHost Find(string id) => _registry.Find(id);
    public void Add(string id, IGameHost host) => _registry.Add(id, host);
    public bool Remove(string id) => _registry.Remove(id);
    public IManagedGameHost Start(string id) => _games.Start(id);
    public IManagedGameHost Start(IManagedGame game) => _games.Start(game);
    public Task<IReadOnlyDictionary<string, string>> SnapshotAndStop(ISnapshotStore store) => _snapshots.SnapshotAndStop(store);
    public Task Restore(ISnapshotStore store) => _snapshots.Restore(store);

    private static T Require<T>(T? service, string operation) where T : class =>
        service ?? throw new InvalidOperationException($"The runtime is not configured for {operation}.");
}
