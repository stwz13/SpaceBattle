namespace Platform.Runtime;

public sealed record WorkerHostBuilder(int Threads, int Capacity, int Replicas)
{
    public WorkerFactories Factories { get; init; } = new();
    private bool Priority { get; init; }

    public WorkerHostBuilder WithPriority(bool enabled) => this with { Priority = enabled };

    private ICommandQueue Inbox(int capacity) => Priority
        ? new PriorityCommandQueue(capacity, new object(), new SemaphoreSlim(0), new())
        : new BlockingCommandQueue(capacity);

    public WorkerHost Build() => new(new WorkerSettings(Threads, Capacity, Replicas, Priority), Factories.ThreadInboxes ?? Inbox, Factories);
}
