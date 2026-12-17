namespace SpaceBattle.Lib;

public sealed class SessionProgramOrderFlow : IProgramOrderSession
{
    private readonly object _gate = new();
    private CancellationTokenSource _generation = new();
    private Task _closing = Task.CompletedTask;
    private readonly IProgramOrderFlow _orders;
    private readonly PlayerProgramSessions _sessions;

    public SessionProgramOrderFlow(IPlayerProgramStore store, PlayerProgramSessions sessions,
        IEnumerable<IPlayerProgramLanguage> languages, IPlayerProgramGame game, IPlayerProgramLimits limits,
        IProgramOrderReader orders)
    {
        ArgumentNullException.ThrowIfNull(languages);
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        _orders = new PlayerProgramService(store, languages.Select(sessions.Bind), game, limits, orders);
    }

    public async Task<ProgramOrder?> ReadOrder(PlayerIdentity player, CancellationToken cancellationToken)
    {
        CancellationTokenSource turn;
        lock (_gate)
        {
            if (!_closing.IsCompletedSuccessfully)
                throw new InvalidOperationException("The previous program generation has not closed.");
            turn = CancellationTokenSource.CreateLinkedTokenSource(_generation.Token, cancellationToken);
        }
        using (turn)
        using (var deadline = _sessions.StartTurn(turn.Token))
        {
            deadline.Token.ThrowIfCancellationRequested();
            return await _orders.ReadOrder(player, deadline.Token).WaitAsync(deadline.Token).ConfigureAwait(false);
        }
    }

    public bool Dispatch(PlayerIdentity player, ProgramOrder? order) => _orders.Dispatch(player, order);

    public Task CloseSessions()
    {
        lock (_gate)
        {
            if (!_closing.IsCompleted) return _closing;
            var previous = _generation;
            _generation = new CancellationTokenSource();
            return _closing = Task.Run(() => Release(previous));
        }
    }

    private async Task Release(CancellationTokenSource previous)
    {
        using (previous)
        {
            try { await previous.CancelAsync().ConfigureAwait(false); }
            finally { await _sessions.CloseSessions().ConfigureAwait(false); }
        }
    }
}
