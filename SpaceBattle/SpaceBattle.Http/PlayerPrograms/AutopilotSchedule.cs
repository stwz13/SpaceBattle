using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed record AutopilotStatus(bool Enabled, long Turns, string Status, DateTimeOffset? UpdatedAt = null,
    Guid? OrderId = null);

internal sealed record AutopilotTarget(PlayerIdentity Player, IManagedGameHost Host, IManagedGame Game)
{
    public bool IsCurrent => Host.State == GameHostState.Running && ReferenceEquals(Host.Game, Game);
}

internal sealed class AutopilotSchedule(TimeProvider time, TimeSpan interval)
{
    private const int Capacity = 128;
    private static readonly AutopilotStatus Off = new(false, 0, "off");
    private static readonly TimeSpan Retention = TimeSpan.FromMinutes(10);
    private readonly TimeProvider _time = time ?? throw new ArgumentNullException(nameof(time));
    private readonly object _gate = new();
    private readonly Dictionary<(string Game, string Player), Entry> _entries = new();
    private readonly HashSet<(string Game, string Player)> _manual = [];

    internal sealed class Entry(AutopilotTarget target, DateTimeOffset now)
    {
        public AutopilotTarget Target { get; } = target;
        public AutopilotStatus View { get; set; } = new(true, 0, "active", now);
        public DateTimeOffset Due { get; set; } = now;
        public bool Running { get; set; }
    }

    private sealed class ManualClaim(Action release) : IDisposable
    {
        public void Dispose() => release();
    }

    public IDisposable? BeginManual(PlayerIdentity player)
    {
        var key = Key(player);
        lock (_gate)
        {
            if (_entries.GetValueOrDefault(key) is { } entry && (entry.View.Enabled || entry.Running)) return null;
            if (!_manual.Add(key)) return null;
            return new ManualClaim(() => { lock (_gate) _manual.Remove(key); });
        }
    }

    public AutopilotStatus Read(PlayerIdentity player)
    {
        lock (_gate) return _entries.GetValueOrDefault(Key(player))?.View ?? Off;
    }

    public AutopilotStatus? Enable(AutopilotTarget target)
    {
        var key = Key(target.Player);
        lock (_gate)
        {
            var current = _entries.GetValueOrDefault(key);
            if (current?.View.Enabled == true) return current.View;
            if (current?.Running == true || _manual.Contains(key)) return null;
            if (current is null && _entries.Count >= Capacity)
            {
                var retired = _entries.Values.Where(entry => !entry.View.Enabled && !entry.Running)
                    .MinBy(entry => entry.View.UpdatedAt);
                if (retired is null) return null;
                _entries.Remove(Key(retired.Target.Player));
            }
            var entry = new Entry(target, _time.GetUtcNow());
            _entries[key] = entry;
            return entry.View;
        }
    }

    public AutopilotStatus Stop(PlayerIdentity player)
    {
        lock (_gate)
        {
            if (!_entries.TryGetValue(Key(player), out var entry)) return Off;
            if (entry.View.Enabled) entry.View = new(false, entry.View.Turns, "off", _time.GetUtcNow());
            return entry.View;
        }
    }

    public Entry? Claim()
    {
        lock (_gate)
        {
            var now = _time.GetUtcNow();
            foreach (var key in _entries.Where(pair => !pair.Value.View.Enabled && !pair.Value.Running &&
                         now - pair.Value.View.UpdatedAt > Retention).Select(pair => pair.Key).ToArray())
                _entries.Remove(key);
            var next = _entries.Values.Where(entry => entry.View.Enabled && !entry.Running && entry.Due <= now)
                .MinBy(entry => entry.Due);
            if (next is not null) next.Running = true;
            return next;
        }
    }

    public void Complete(Entry entry, string status, bool enabled, Func<Guid?>? dispatch = null)
    {
        lock (_gate)
        {
            entry.Running = false;
            if (!entry.View.Enabled) return;
            var orderId = dispatch?.Invoke();
            var now = _time.GetUtcNow();
            entry.Due = now + (status == "retrying" ? TimeSpan.FromSeconds(5) : interval);
            var turns = entry.View.Turns + (status is "queued" or "skipped" ? 1 : 0);
            entry.View = new(enabled, turns, status, now, orderId);
        }
    }

    private static (string Game, string Player) Key(PlayerIdentity player) => (player.GameId, player.PlayerId);
}
