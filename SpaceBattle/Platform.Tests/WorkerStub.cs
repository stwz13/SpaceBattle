namespace Platform.Tests;

internal sealed class WorkerStub : IServerThreadCatalog, ICommandReceiver
{
    private readonly BlockingCommandQueue _inbox = new(1);
    public TaskCompletionSource Lifetime { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public ServerThread Thread { get; }
    public ServerWorkPool Pool { get; }
    public IReadOnlyList<(string Id, IServerThread Thread, Task? Completion)> Threads =>
        [("worker", Thread, Lifetime.Task)];
    public WorkerStub()
    {
        var scheduler = new QueueScheduler();
        Thread = new ServerThread(_inbox, new BlockingCommandQueue(), scheduler, new ExceptionFactory(),
            new ServerThreadLoop(_inbox, scheduler, this));
        var ring = new ConsistentHashRing<IServerThread>(new FnvHashFunction(), 4);
        ring.Add("worker", Thread);
        Pool = new ServerWorkPool(ring, this);
    }
    public void Receive(ICommand command) => command.Execute();
    public void Step() => _inbox.Take().Execute();
}
