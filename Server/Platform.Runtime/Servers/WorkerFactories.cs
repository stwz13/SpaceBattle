namespace Platform.Runtime;

public sealed class WorkerFactories
{
    public Func<IScheduler>? ThreadSchedulers { get; private set; }
    public Func<int, ICommandQueue>? ThreadInboxes { get; private set; }
    public IServerThreadTopologyFactory? ThreadTopology { get; private set; }
    public IServerThreadRemovalExecutor? ThreadRemoval { get; private set; }
    public IServerThreadLoopFactory? ThreadLoops { get; private set; }

    internal WorkerThreadFactory CreateThreadFactory(int capacity, Func<int, ICommandQueue> defaultInbox,
        ICommandReceiver receiver) =>
        new(capacity, ThreadInboxes ?? defaultInbox, ThreadSchedulers ?? (() => new QueueScheduler()),
            ThreadLoops, receiver);

    public void UseThreadSchedulerFactory(Func<IScheduler> factory) =>
        ThreadSchedulers = factory ?? throw new ArgumentNullException(nameof(factory));
    public void UseThreadInboxFactory(Func<int, ICommandQueue> factory) =>
        ThreadInboxes = factory ?? throw new ArgumentNullException(nameof(factory));
    public void UseThreadTopologyFactory(IServerThreadTopologyFactory factory) =>
        ThreadTopology = factory ?? throw new ArgumentNullException(nameof(factory));
    public void UseThreadRemovalExecutor(IServerThreadRemovalExecutor executor) =>
        ThreadRemoval = executor ?? throw new ArgumentNullException(nameof(executor));
    public void UseThreadLoopFactory(IServerThreadLoopFactory factory) =>
        ThreadLoops = factory ?? throw new ArgumentNullException(nameof(factory));
}
