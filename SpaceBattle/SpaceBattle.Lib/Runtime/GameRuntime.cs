namespace SpaceBattle.Lib;

public sealed partial class GameRuntime(IServer server, IManagedGameRegistry registry,
    IGameLifecycle games, IServerSnapshots snapshots) : IGameRuntime
{
    public GameRuntime(IServer server, IManagedGameRegistry registry, IGameLifecycle games, IServerSnapshots snapshots,
        IGameTransferService transfers, IGameRebalanceService rebalancing, IThreadRemoval threadRemoval)
        : this(server, registry, games, snapshots)
    {
        Transfers = transfers ?? throw new ArgumentNullException(nameof(transfers));
        Rebalancing = rebalancing ?? throw new ArgumentNullException(nameof(rebalancing));
        ThreadRemoval = threadRemoval ?? throw new ArgumentNullException(nameof(threadRemoval));
    }

    public IServer Server => server;
    public IReadOnlyCollection<IManagedGameHost> Games => registry.Games;
    public IGameHost Find(string id) => registry.Find(id);
    public void Add(string id, IGameHost host) => registry.Add(id, host);
    public bool Remove(string id) => registry.Remove(id);
    public IManagedGameHost Start(string id) => games.Start(id);
    public IManagedGameHost Start(IManagedGame game) => games.Start(game);
    public Task<IReadOnlyDictionary<string, string>> SnapshotAndStop(ISnapshotStore store) => snapshots.SnapshotAndStop(store);
    public Task Restore(ISnapshotStore store) => snapshots.Restore(store);

    private static T Require<T>(T? service, string operation) where T : class =>
        service ?? throw new InvalidOperationException($"The runtime is not configured for {operation}.");
}
