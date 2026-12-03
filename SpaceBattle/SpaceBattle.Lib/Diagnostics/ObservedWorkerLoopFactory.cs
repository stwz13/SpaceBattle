namespace SpaceBattle.Lib;

internal sealed class ObservedWorkerLoopFactory : IServerThreadLoopFactory
{
    public IServerThreadLoop Create(ICommandConsumer inbox, IScheduler scheduler, ICommandReceiver executor)
    {
        var measurements = new WorkerMeasurements();
        var receiver = new ObservedWorkerReceiver(executor, measurements);
        return new ServerThreadLoop(inbox, scheduler, receiver)
        {
            Measurements = measurements,
            BeforeScheduledCommand = receiver.MarkScheduled
        };
    }
}

internal sealed class ObservedWorkerReceiver(ICommandReceiver inner, WorkerMeasurements measurements) : ICommandReceiver
{
    private readonly ICommandReceiver _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly WorkerMeasurements _measurements = measurements ?? throw new ArgumentNullException(nameof(measurements));
    private bool _scheduled;

    internal void MarkScheduled() => _scheduled = true;

    public void Receive(ICommand command)
    {
        var scheduled = _scheduled;
        _scheduled = false;
        _measurements.Receive(_inner, command, scheduled);
    }
}
