using ICommand = Platform.Runtime.ICommand;
using App;

namespace SpaceBattle.Lib;

public class RegisterIoCDependencyServerThread : ICommand
{
    private readonly int _inboxCapacity;
    private readonly Func<ICommandQueue>? _queueFactory;
    internal Func<int, ICommandQueue>? Inbox { get; init; }
    internal Func<IScheduler>? Scheduler { get; init; }
    internal IServerThreadLoopFactory? LoopFactory { get; init; }

    public RegisterIoCDependencyServerThread(int inboxCapacity, Func<ICommandQueue> queueFactory) : this(inboxCapacity)
    {
        ArgumentNullException.ThrowIfNull(queueFactory);
        _queueFactory = queueFactory;
    }

    public RegisterIoCDependencyServerThread(int inboxCapacity = int.MaxValue)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(inboxCapacity, 1);
        _inboxCapacity = inboxCapacity;
    }

    public void Execute()
    {
        Register(ServerThreadDependencies.Create, args =>
        {
            if (args.Length != 0)
            {
                throw new ArgumentException("A server thread takes no arguments.");
            }
            var inbox = Inbox?.Invoke(_inboxCapacity) ?? _queueFactory?.Invoke() ?? new BlockingCommandQueue(_inboxCapacity);
            var scheduler = Scheduler?.Invoke() ?? new QueueScheduler();
            var commands = new SafeThreadCommandReceiver(Ioc.Resolve<IExceptionHandler>(ServerThreadDependencies.ExceptionHandler));
            var processing = LoopFactory is { } factory ? factory.Create(inbox, scheduler, commands)
                : new ServerThreadLoop(inbox, scheduler, commands);
            return new ServerThread(inbox, new BlockingCommandQueue(), scheduler,
                Ioc.Resolve<IExceptionFactory>(ExceptionDependencies.Factory), processing);
        });
        new RegisterIoCDependencyThreadStop(ServerThreadDependencies.HardStop,
            (thread, errors) => new HardStopCommand(thread, errors)).Execute();
        new RegisterIoCDependencyThreadStop(ServerThreadDependencies.SoftStop,
            (thread, errors) => new SoftStopCommand(thread, errors)).Execute();
    }

    private static void Register(string key, Func<object[], object> strategy) =>
        Ioc.Resolve<App.ICommand>("IoC.Register", key, strategy).Execute();
}
