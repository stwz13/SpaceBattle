namespace SpaceBattle.Lib;

/// <summary>Observes the queue on the game worker and starts the idle interval when work drains.</summary>
internal sealed class IdleObservedGame(IGame game, TimeProvider clock) : IGame
{
    private readonly object _gate = new();
    private long? _emptySince;

    public string Id => game.Id;
    public bool HasCommands => game.HasCommands;
    public IReadOnlyCollection<ICommand> Pending => game.Pending;

    public void Post(ICommand command)
    {
        game.Post(command);
        MarkBusy();
    }

    public void Execute()
    {
        if (game.HasCommands) MarkBusy();
        try { game.Execute(); }
        finally { ObserveQueue(); }
    }

    public void ObserveQueue()
    {
        lock (_gate)
        {
            if (game.HasCommands) _emptySince = null;
            else _emptySince ??= clock.GetTimestamp();
        }
    }

    private void MarkBusy()
    {
        lock (_gate) _emptySince = null;
    }

    // The worker may finish an accepted command before the producer returns.
    // Preserve busy state and postpone any deadline that already exists.
    public void WorkAccepted()
    {
        lock (_gate)
            if (_emptySince.HasValue) _emptySince = clock.GetTimestamp();
    }

    public TimeSpan Remaining(TimeSpan timeout)
    {
        lock (_gate)
            return _emptySince.HasValue ? timeout - clock.GetElapsedTime(_emptySince.Value) : timeout;
    }
}
