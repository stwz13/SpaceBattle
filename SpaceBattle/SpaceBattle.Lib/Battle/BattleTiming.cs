namespace SpaceBattle.Lib;

internal sealed class BattleTiming(BattleClock clock, IBattleTimePolicy policy, ProjectileLifetime projectiles) : IBattleTiming
{
    private readonly BattleClock _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    private readonly IBattleTimePolicy _policy = policy ?? throw new ArgumentNullException(nameof(policy));
    private readonly ProjectileLifetime _projectiles = projectiles ?? throw new ArgumentNullException(nameof(projectiles));

    public void Start() => _clock.Start();
    public void Pause() => _clock.Pause();
    public bool IsBattleExpired => _policy.IsBattleExpired(_clock.Elapsed);
    public IEnumerable<IGameItem> ExpiredProjectiles(IEnumerable<IGameItem> flying) => _projectiles.Expired(flying, _clock.Elapsed);
    public BattleTimingSnapshot Save() => new(_clock.Elapsed, _projectiles.Save());
}

internal sealed class BattleClock(TimeProvider clock, TimeSpan elapsed)
{
    private readonly TimeProvider _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    private TimeSpan _elapsed = elapsed;
    private long? _startedAt;

    public TimeSpan Elapsed => _startedAt is long start ? _elapsed + _clock.GetElapsedTime(start) : _elapsed;

    public void Start() => _startedAt ??= _clock.GetTimestamp();

    public void Pause()
    {
        _elapsed = Elapsed;
        _startedAt = null;
    }
}

internal sealed class ProjectileLifetime
{
    private readonly Func<TimeSpan, bool> _isExpired;
    private readonly Dictionary<string, TimeSpan> _launches;

    public ProjectileLifetime(Func<TimeSpan, bool> isExpired, IReadOnlyDictionary<string, TimeSpan>? restored)
    {
        _isExpired = isExpired ?? throw new ArgumentNullException(nameof(isExpired));
        _launches = new Dictionary<string, TimeSpan>(restored ?? new Dictionary<string, TimeSpan>(), StringComparer.Ordinal);
    }

    public IEnumerable<IGameItem> Expired(IEnumerable<IGameItem> projectiles, TimeSpan elapsed)
    {
        var flying = projectiles.ToDictionary(item => (string)item.GetProperty(SerializationDependencies.IdProperty),
            StringComparer.Ordinal);
        foreach (var id in _launches.Keys.Where(id => !flying.ContainsKey(id)).ToArray()) _launches.Remove(id);
        foreach (var (id, item) in flying)
        {
            if (_launches.TryAdd(id, elapsed)) continue;
            if (_isExpired(elapsed - _launches[id])) yield return item;
        }
    }

    public IReadOnlyDictionary<string, TimeSpan> Save() => _launches;
}

internal sealed record BattleTimingSnapshot(TimeSpan Elapsed, IReadOnlyDictionary<string, TimeSpan> LaunchedAt);
