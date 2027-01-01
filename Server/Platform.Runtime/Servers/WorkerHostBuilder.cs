namespace Platform.Runtime;

public sealed record WorkerHostBuilder(int Threads, int Capacity, int Replicas)
{
    public WorkerFactories Factories { get; init; } = new();
    public Func<IWorkerPlacement> PlacementFactory { get; init; } = () => new WorkerPlacement();
    private Func<int, IConsistentHashRing<IServerThread>>? _routes;
    public Func<int, IConsistentHashRing<IServerThread>> RouteFactory
    {
        get => _routes ?? DefaultRoutes(new FnvHashFunction());
        init => _routes = value ?? throw new ArgumentNullException(nameof(value));
    }

    public Action Configure { get; init; } = () => { };

    internal IConsistentHashRing<IServerThread> CreateRoutes() =>
        (_routes ?? DefaultRoutes(WorkerDependencies.Hash.Resolve()))(Replicas);

    private static Func<int, IConsistentHashRing<IServerThread>> DefaultRoutes(IHashFunction hash) =>
        replicas => new ConsistentHashRing<IServerThread>(hash, replicas);

    private bool Priority { get; init; }

    public WorkerHostBuilder WithPriority(bool enabled) => this with { Priority = enabled };

    public WorkerHost Build() => new(Compose);

    internal WorkerRuntime Compose(ICommandReceiver receiver)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(Capacity, 1, "capacity");
        ArgumentNullException.ThrowIfNull(Factories);
        ArgumentNullException.ThrowIfNull(PlacementFactory);
        var settings = new WorkerSettings(Threads, Capacity, Replicas, Priority);
        return WorkerComposition.Create(this, settings, receiver);
    }
}
