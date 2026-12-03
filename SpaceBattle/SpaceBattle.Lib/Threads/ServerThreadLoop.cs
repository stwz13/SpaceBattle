namespace SpaceBattle.Lib;

public sealed class ServerThreadLoop : IServerThreadLoop
{
    private readonly ICommandConsumer _inbox;
    private readonly IScheduler _scheduler;
    private readonly ICommandReceiver _executor;
    private Action _behaviour;
    private bool _running = true;
    internal WorkerMeasurements? Measurements { get; init; }
    internal Action? BeforeScheduledCommand { get; init; }

    public ServerThreadLoop(ICommandConsumer inbox, IScheduler scheduler, ICommandReceiver executor)
    {
        _inbox = inbox ?? throw new ArgumentNullException(nameof(inbox));
        _scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
        _executor = executor ?? throw new ArgumentNullException(nameof(executor));
        _behaviour = Process;
    }

    public bool IsRunning => Volatile.Read(ref _running);
    public void Step() => Volatile.Read(ref _behaviour)();

    public void UpdateBehaviour(Action behaviour)
    {
        ArgumentNullException.ThrowIfNull(behaviour);
        Volatile.Write(ref _behaviour, behaviour);
    }

    public void StopImmediately() => Volatile.Write(ref _running, false);
    public void SwitchToDrain() => UpdateBehaviour(Drain);

    private void Process()
    {
        if (_scheduler.HasCommand())
        {
            RunNew();
            RunScheduled();
        }
        else
        {
            _executor.Receive(_inbox.Take());
        }
    }

    private void Drain()
    {
        if (_inbox.Count == 0 && !_scheduler.HasCommand())
        {
            StopImmediately();
            return;
        }
        RunNew();
        RunScheduled();
    }

    private void RunNew()
    {
        if (_inbox.TryTake(out var command))
            _executor.Receive(command);
    }

    private void RunScheduled()
    {
        if (IsRunning && _scheduler.HasCommand())
        {
            BeforeScheduledCommand?.Invoke();
            _executor.Receive(_scheduler.Select());
        }
    }
}
