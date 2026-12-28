namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyPriorityThreads(int capacity = int.MaxValue) : ICommand
{
    internal Func<int, ICommandQueue>? Inbox { get; init; }
    internal Func<IScheduler>? Scheduler { get; init; }
    internal IServerThreadLoopFactory? LoopFactory { get; init; }

    public void Execute()
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        new RegisterIoCDependencyServerThread(capacity, () => CreateQueue(capacity))
        {
            Inbox = Inbox,
            Scheduler = Scheduler,
            LoopFactory = LoopFactory
        }.Execute();
        IoCRegistrar.Register("Queues.Priority", _ => CreateQueue(capacity));
        IoCRegistrar.Register("Commands.Priority", args => args is [ICommand command, int priority]
            ? new PrioritizedCommand(command, priority) : throw new ArgumentException("Expected command and priority."));
    }
    private static PriorityCommandQueue CreateQueue(int capacity) =>
        new(capacity, new object(), new SemaphoreSlim(0), new PriorityQueue<ICommand, (long, long)>());
}
