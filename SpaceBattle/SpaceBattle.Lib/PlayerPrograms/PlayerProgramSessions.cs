namespace SpaceBattle.Lib;

public interface IPlayerProgramSession : IAsyncDisposable
{
    Task<string> Run(string source, ProgramTurn turn, CancellationToken cancellationToken);
}

public interface IPlayerProgramSessionLanguage : IPlayerProgramLanguage
{
    IPlayerProgramSession Open(string game, string player);
}

public interface IProgramSessionOwner
{
    Task CloseSessions();
}

/// <summary>One frozen program per participant. A suspended generation releases every opened session.</summary>
public sealed class PlayerProgramSessions : IProgramSessionOwner
{
    private readonly Dictionary<(string Game, string Player), IPlayerProgramSession> _players = [];

    private readonly TimeSpan _timeout;

    public PlayerProgramSessions(TimeSpan timeout)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);
        _timeout = timeout;
    }

    internal CancellationTokenSource StartTurn(CancellationToken cancellationToken)
    {
        var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(_timeout);
        return deadline;
    }

    internal Task<string> Run(IPlayerProgramSessionLanguage language, string source, ProgramTurn turn, CancellationToken token)
    {
        IPlayerProgramSession? session;
        lock (_players)
        {
            token.ThrowIfCancellationRequested();
            var key = (turn.GameId, turn.PlayerId);
            if (!_players.TryGetValue(key, out session))
            {
                session = language.Open(key.GameId, key.PlayerId);
                _players.Add(key, session);
            }
        }
        return session.Run(source, turn, token);
    }

    public Task CloseSessions()
    {
        KeyValuePair<(string Game, string Player), IPlayerProgramSession>[] players;
        lock (_players) players = _players.ToArray();
        return Task.WhenAll(players.Select(Close));
    }

    private async Task Close(KeyValuePair<(string Game, string Player), IPlayerProgramSession> entry)
    {
        await entry.Value.DisposeAsync().ConfigureAwait(false);
        lock (_players) _players.Remove(entry.Key);
    }

    internal IPlayerProgramLanguage Bind(IPlayerProgramLanguage language) =>
        language is IPlayerProgramSessionLanguage reusable ? new BoundLanguage(this, reusable) : language;

    private sealed class BoundLanguage(PlayerProgramSessions sessions, IPlayerProgramSessionLanguage language) : IPlayerProgramLanguage
    {
        public string Name => language.Name;
        public Task<string> Run(string source, ProgramTurn turn, CancellationToken cancellationToken) =>
            sessions.Run(language, source, turn, cancellationToken);
    }
}
