namespace Platform.Runtime;

/// <summary>Each call creates a worker with its own inbox, scheduler and processing loop.</summary>
internal sealed class WorkerThreadFactory(int capacity, Func<int, ICommandQueue> inboxFactory,
    Func<IScheduler> schedulerFactory, IServerThreadLoopFactory? loops, ICommandReceiver receiver)
{
    public IServerThread Create()
    {
        var inbox = new FairInbox(inboxFactory(capacity), capacity);
        var scheduler = schedulerFactory();
        var loop = loops is null
            ? new ServerThreadLoop(inbox, scheduler, receiver)
            : loops.Create(inbox, scheduler, receiver);
        return new ServerThread(inbox, new BlockingCommandQueue(), scheduler, new ExceptionFactory(), loop);
    }
}
