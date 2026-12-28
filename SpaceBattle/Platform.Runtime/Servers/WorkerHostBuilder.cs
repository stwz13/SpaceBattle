namespace Platform.Runtime;

public sealed record WorkerHostBuilder(int Threads, int Capacity, int Replicas)
{
    public WorkerFactories Factories { get; init; } = new();
    private Func<int, ICommandQueue> Inbox { get; init; } = capacity => new BlockingCommandQueue(capacity);

    public WorkerHostBuilder WithPriority(bool enabled) => enabled
        ? this with { Inbox = capacity => new PriorityCommandQueue(capacity, new object(), new SemaphoreSlim(0), new()) }
        : this;

    public WorkerHost Build() => new(Threads, Capacity, Replicas, Factories.ThreadInboxes ?? Inbox, Factories);
}
