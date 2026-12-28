namespace SpaceBattle.Plugins.PlayerMatchmaking;

internal sealed record MatchAssignment(string GameId, string OpponentId);
internal readonly record struct MatchmakingStatus(bool IsWaiting, MatchAssignment? Match);

internal sealed class MatchmakingQueue(IPairingStrategy pairing, IMatchLobbyFactory lobbies, TimeProvider clock)
{
    private static readonly TimeSpan WaitLifetime = TimeSpan.FromMinutes(2);
    private readonly IPairingStrategy _pairing = pairing ?? throw new ArgumentNullException(nameof(pairing));
    private readonly IMatchLobbyFactory _lobbies = lobbies ?? throw new ArgumentNullException(nameof(lobbies));
    private readonly TimeProvider _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    private readonly object _gate = new();
    private readonly List<WaitingPlayer> _waiting = [];
    private readonly Dictionary<string, MatchAssignment> _matches = new(StringComparer.Ordinal);

    public MatchmakingStatus Join(string player)
    {
        lock (_gate)
        {
            var now = _clock.GetUtcNow();
            RemoveExpired(now);
            if (_matches.TryGetValue(player, out var match)) return new(false, match);

            var position = _waiting.FindIndex(entry => entry.PlayerId == player);
            if (position >= 0)
            {
                _waiting[position] = new WaitingPlayer(player, now + WaitLifetime);
                return new(true, null);
            }

            var opponent = _pairing.SelectOpponent(player, _waiting.Select(entry => entry.PlayerId).ToArray());
            if (opponent is null)
            {
                _waiting.Add(new WaitingPlayer(player, now + WaitLifetime));
                return new(true, null);
            }

            // Commit the pairing only after the existing lobby factory succeeds.
            var id = _lobbies.Create(opponent, player);
            var assignment = new MatchAssignment(id, opponent);
            _matches.Add(opponent, new MatchAssignment(id, player));
            _matches.Add(player, assignment);
            _waiting.RemoveAll(entry => entry.PlayerId == opponent);
            return new(false, assignment);
        }
    }

    public MatchmakingStatus Status(string player)
    {
        lock (_gate)
        {
            RemoveExpired(_clock.GetUtcNow());
            return new(_waiting.Exists(entry => entry.PlayerId == player), _matches.GetValueOrDefault(player));
        }
    }

    public void Leave(string player)
    {
        lock (_gate)
        {
            _waiting.RemoveAll(entry => entry.PlayerId == player);
            _matches.Remove(player);
        }
    }

    private void RemoveExpired(DateTimeOffset now) => _waiting.RemoveAll(entry => entry.ExpiresAt <= now);

    private sealed record WaitingPlayer(string PlayerId, DateTimeOffset ExpiresAt);
}
