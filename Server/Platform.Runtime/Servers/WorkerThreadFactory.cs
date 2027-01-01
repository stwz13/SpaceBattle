namespace Platform.Runtime;

/// <summary>Each call creates a worker with its own inbox, scheduler and processing loop.</summary>
internal sealed class WorkerThreadFactory(int capacity, Func<int, ICommandQueue> inboxFactory,
    Func<IScheduler> schedulerFactory, Func<ICommandConsumer, IScheduler, ICommandReceiver, IServerThreadLoop> loopFactory, ICommandReceiver receiver)
{
    public IServerThread Create()
    {
        var inbox = new FairInbox(inboxFactory(capacity), capacity);
        var scheduler = schedulerFactory();
        var loop = loopFactory(inbox, scheduler, receiver);
        return new ServerThread(inbox, new BlockingCommandQueue(), scheduler, new ExceptionFactory(), loop);
    }
}
