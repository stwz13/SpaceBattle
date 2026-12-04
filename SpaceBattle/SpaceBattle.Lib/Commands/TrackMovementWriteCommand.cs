namespace SpaceBattle.Lib;

internal sealed class TrackMovementWriteCommand(ICommand write, Func<Vector> readPosition, Vector requested,
    Action ensureCanMove, Action<MovementSegment> record) : ICommand
{
    private readonly ICommand _write = write ?? throw new ArgumentNullException(nameof(write));
    private readonly Func<Vector> _readPosition = readPosition ?? throw new ArgumentNullException(nameof(readPosition));
    private readonly Vector _requested = requested ?? throw new ArgumentNullException(nameof(requested));
    private readonly Action _ensureCanMove = ensureCanMove ?? throw new ArgumentNullException(nameof(ensureCanMove));
    private readonly Action<MovementSegment> _record = record ?? throw new ArgumentNullException(nameof(record));

    public void Execute()
    {
        _ensureCanMove();
        var planned = new MovementSegment(_readPosition(), _requested);
        _write.Execute();
        _record(planned.WithEnd(_readPosition()));
    }
}
