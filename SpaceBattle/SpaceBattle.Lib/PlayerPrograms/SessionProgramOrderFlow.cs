namespace SpaceBattle.Lib;

public sealed class SessionProgramOrderFlow : IProgramOrderFlow, IProgramSessionOwner
{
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
        using var deadline = _sessions.StartTurn(cancellationToken);
        return await _orders.ReadOrder(player, deadline.Token).ConfigureAwait(false);
    }

    public bool Dispatch(PlayerIdentity player, ProgramOrder? order) => _orders.Dispatch(player, order);

    public Task CloseSessions() => _sessions.CloseSessions();
}
