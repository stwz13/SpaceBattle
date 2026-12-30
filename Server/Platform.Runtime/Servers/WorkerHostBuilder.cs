namespace Platform.Runtime;

public sealed record WorkerHostBuilder(int Threads, int Capacity, int Replicas)
{
    public WorkerFactories Factories { get; init; } = new();
    public Func<IWorkerPlacement> PlacementFactory { get; init; } = () => new WorkerPlacement();
    public Func<int, IConsistentHashRing<IServerThread>> RouteFactory { get; init; } =
        replicas => new ConsistentHashRing<IServerThread>(new FnvHashFunction(), replicas);

    private bool Priority { get; init; }

    public WorkerHostBuilder WithPriority(bool enabled) => this with { Priority = enabled };

    private ICommandQueue Inbox(int capacity) => Priority
        ? new PriorityCommandQueue(capacity, new object(), new SemaphoreSlim(0), new())
        : new BlockingCommandQueue(capacity);

    public WorkerHost Build() => new(Compose);

    internal WorkerRuntime Compose(ICommandReceiver receiver)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(Capacity, 1, "capacity");
        ArgumentNullException.ThrowIfNull(Factories);
        ArgumentNullException.ThrowIfNull(PlacementFactory);
        ArgumentNullException.ThrowIfNull(RouteFactory);
        var settings = new WorkerSettings(Threads, Capacity, Replicas, Priority);
        var threads = Factories.CreateThreadFactory(Capacity, Inbox, receiver);
        return WorkerComposition.Create(settings, threads.Create, RouteFactory(Replicas), PlacementFactory(),
            Factories.ThreadTopology, Factories.ThreadRemoval);
    }
}
