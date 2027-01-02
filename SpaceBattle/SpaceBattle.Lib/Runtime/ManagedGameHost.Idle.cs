namespace SpaceBattle.Lib;

public sealed partial class ManagedGameHost : IGameIdleTarget
{
    internal IdleObservedGame? IdleGame { get; set; }

    IGameIdleTarget IManagedGameHost.IdleTarget => this;
    IdleObservedGame? IGameIdleTarget.IdleGame => IdleGame;

    TimeSpan IGameIdleTarget.IdleRemaining(TimeSpan timeout)
    {
        lock (_gate) return IdleRemaining(timeout);
    }

    private TimeSpan IdleRemaining(TimeSpan timeout) => IdleGame?.Remaining(timeout) ?? timeout;

    private Func<IGameRunner, ICommandTarget, Action, Task> ObserveEnqueue(
        Func<IGameRunner, ICommandTarget, Action, Task> enqueue) => (runner, thread, action) =>
    {
        var completion = enqueue(runner, thread, action);
        IdleGame?.WorkAccepted();
        return completion;
    };

    async Task<bool> IGameIdleTarget.ExpireIfIdle(TimeSpan timeout, ManagedGameRegistry registry, SemaphoreSlim lifecycle)
    {
        Task cleanup = Task.CompletedTask;
        var acquired = false;
        var stopped = false;
        try
        {
            Task probe;
            lock (_gate)
            {
                if (!_lifecycle.State.CanExecute) return false;
                var owner = _thread;
                probe = _invoke(owner, () =>
                {
                    lock (_gate)
                    {
                        if (!ReferenceEquals(owner, _thread) || !_lifecycle.State.CanExecute || _game.HasCommands
                            || !registry.IsCurrent(this) || IdleRemaining(timeout) > TimeSpan.Zero) return;
                        if (!lifecycle.Wait(0)) return;
                        acquired = true;
                        _lifecycle.Stop();
                        _game.Paused = true;
                        stopped = true;
                    }
                    using var scope = _game.Scope.Enter();
                    cleanup = Activation.SuspendAsync();
                });
            }
            await probe.ConfigureAwait(false);
            await cleanup.ConfigureAwait(false);
            return stopped;
        }
        finally
        {
            if (stopped) registry.RemoveCurrent(this);
            if (acquired) lifecycle.Release();
        }
    }
}
