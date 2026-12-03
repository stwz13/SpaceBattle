namespace SpaceBattle.Lib;

internal sealed class ObservedGameQueue(IGameQueue inner, GameMeasurements measurements) : IGameQueue
{
    private readonly IGameQueue _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    public GameMeasurements Measurements { get; } = measurements ?? throw new ArgumentNullException(nameof(measurements));
    public bool HasCommands => _inner.HasCommands;
    public IReadOnlyCollection<ICommand> Pending => _inner.Pending;

    public void Enqueue(ICommand command)
    {
        _inner.Enqueue(command);
        Measurements.Enqueued();
    }

    public ICommand Dequeue()
    {
        var command = _inner.Dequeue();
        Measurements.Dequeued();
        return command;
    }
}
