using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

internal sealed class SessionAutomaticProgramBattle(AutomaticProgramBattle battle, IProgramSessionOwner sessions,
    string gameId, TimeProvider clock, TimeSpan interval, Action<string, Exception> report)
    : IGameMechanicLifecycle, IGameSuspensionCleanup
{
    private readonly IProgramSessionOwner _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
    private readonly TimeProvider _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    private readonly Action<string, Exception> _report = report ?? throw new ArgumentNullException(nameof(report));
    private bool _active;
    private DateTimeOffset _retryAfter;

    public AutomaticProgramBattle Battle { get; } = battle ?? throw new ArgumentNullException(nameof(battle));

    public Task SuspensionCleanup { get; private set; } = Task.CompletedTask;

    public void Activate()
    {
        if (_active) return;
        Battle.Activate();
        _active = true;
        _retryAfter = _clock.GetUtcNow();
    }

    public void Suspend()
    {
        if (!_active) return;
        _active = false;
        Battle.Suspend();
        if (SuspensionCleanup.IsCompleted) SuspensionCleanup = CloseSessions();
    }

    public void Tick()
    {
        if (!_active) return;
        var now = _clock.GetUtcNow();
        if (now < _retryAfter) return;
        if (SuspensionCleanup.IsCompletedSuccessfully)
        {
            Battle.Tick();
            return;
        }
        if (!SuspensionCleanup.IsFaulted) return;
        _retryAfter = now + interval;
        SuspensionCleanup = CloseSessions();
    }

    private Task CloseSessions() => Task.Run(async () =>
    {
        try { await _sessions.CloseSessions().ConfigureAwait(false); }
        catch (Exception error)
        {
            _report($"Could not release automatic program sessions in {gameId}.", error);
            throw;
        }
    });
}
