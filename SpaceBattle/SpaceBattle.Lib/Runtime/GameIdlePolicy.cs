using System.Globalization;

namespace SpaceBattle.Lib;

/// <summary>One non-overlapping deadline per published game, measured on a monotonic clock.</summary>
public sealed class GameIdlePolicy
{
    public const string Variable = "SPACEBATTLE_GAME_IDLE_TIMEOUT";
    private readonly TimeProvider _clock;
    private readonly TimeSpan _timeout;
    private readonly ManagedGameRegistry _registry;
    private readonly IServerAvailability _server;
    private readonly SemaphoreSlim _lifecycle;

    private GameIdlePolicy(TimeProvider clock, TimeSpan timeout, ManagedGameRegistry registry,
        IServerAvailability server, SemaphoreSlim lifecycle)
    {
        _clock = clock;
        _timeout = timeout;
        _registry = registry;
        _server = server;
        _lifecycle = lifecycle;
    }

    public static GameIdlePolicy? Configure(Func<string, string?> read, TimeProvider clock,
        ManagedGameRegistry registry, IServerAvailability server, SemaphoreSlim lifecycle)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(server);
        ArgumentNullException.ThrowIfNull(lifecycle);
        var value = read(Variable);
        if (value == null) return null;
        if (!TimeSpan.TryParseExact(value, "c", CultureInfo.InvariantCulture, out var timeout)
            || timeout.TotalMilliseconds < 1 || timeout.TotalMilliseconds > uint.MaxValue - 1)
            throw new ArgumentException($"Invalid {Variable}. Expected a positive timer interval in TimeSpan c format.");

        return new GameIdlePolicy(clock, timeout, registry, server, lifecycle);
    }

    internal IdleObservedGame Observe(IGame game) => new(game, _clock);

    public void Watch(IManagedGameHost host)
    {
        var target = host.IdleTarget;
        if (target != null)
            new Deadline(_clock, _timeout, _registry, _server, _lifecycle, target).Start();
    }

    private sealed class Deadline(TimeProvider clock, TimeSpan timeout, ManagedGameRegistry registry,
        IServerAvailability server, SemaphoreSlim lifecycle, IGameIdleTarget host)
    {
        private ITimer _timer = null!;

        public void Start()
        {
            _timer = clock.CreateTimer(state => _ = Check(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            Arm(timeout);
        }

        private void Arm(TimeSpan delay) => _timer.Change(delay, Timeout.InfiniteTimeSpan);

        private async Task Check()
        {
            try
            {
                if (!server.IsRunning || !registry.IsCurrent(host))
                {
                    _timer.Dispose();
                    return;
                }
                var remaining = host.IdleRemaining(timeout);
                if (remaining > TimeSpan.Zero)
                {
                    Arm(remaining);
                    return;
                }
                if (await host.ExpireIfIdle(timeout, registry, lifecycle).ConfigureAwait(false))
                    _timer.Dispose();
                else Arm(timeout);
            }
            catch (Exception error)
            {
                System.Diagnostics.Trace.TraceError("Game {0} idle cleanup failed: {1}", host.Id, error);
                Arm(timeout);
            }
        }
    }
}
