namespace SpaceBattle.Lib;

internal sealed class ObservedWorkerProducer(ICommandProducer inner, WorkerMeasurements measurements) : ICommandProducer
{
    private readonly ICommandProducer _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly WorkerMeasurements _measurements = measurements ?? throw new ArgumentNullException(nameof(measurements));

    public void Add(ICommand command) => _inner.Add(command);
    public bool TryAdd(ICommand command) => _measurements.TryAdd(_inner, command);
    public void AddFirst(ICommand command) => _inner.AddFirst(command);
    public void CompleteAdding() => _inner.CompleteAdding();
}
