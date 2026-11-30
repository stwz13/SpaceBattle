namespace SpaceBattle.Lib;

internal sealed class BattleTiming(BattleClock clock, IBattleTimePolicy policy, ProjectileLifetime projectiles) : IBattleTiming
    , IBattleElapsed
{
    private readonly BattleClock _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    private readonly IBattleTimePolicy _policy = policy ?? throw new ArgumentNullException(nameof(policy));
    private readonly ProjectileLifetime _projectiles = projectiles ?? throw new ArgumentNullException(nameof(projectiles));

    public void Start() => _clock.Start();
    public void Pause() => _clock.Pause();
    public TimeSpan Elapsed => _clock.Elapsed;
    public bool IsBattleExpired => _policy.IsBattleExpired(_clock.Elapsed);
    public IEnumerable<IGameItem> ExpiredProjectiles(IEnumerable<IGameItem> flying) => _projectiles.Expired(flying, _clock.Elapsed);
    public BattleTimingSnapshot Save() => new(_clock.Elapsed, _projectiles.Save());
}
