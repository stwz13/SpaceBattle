using System.Runtime.ExceptionServices;

namespace SpaceBattle.Lib;

internal sealed class GameMechanicActivation
{
    private readonly List<ActiveMechanic> _active = [];
    private bool _running;
    public Task SuspensionCleanup { get; private set; } = Task.CompletedTask;

    public void Activate(IEnumerable<Func<IGamePluginServices, IGameMechanicLifecycle>> factories, IGamePluginServices services)
    {
        if (_running) return;
        Start(factories, services);
        _running = true;
    }

    public void Suspend()
    {
        _running = false;
        var failures = Stop(_active.ToArray());
        if (failures.Count > 0) throw new AggregateException("Game mechanic suspension failed.", failures);
    }

    public void Change(IGameScope previous, IGameScope candidate,
        IReadOnlyList<Func<IGamePluginServices, IGameMechanicLifecycle>> factories, IGamePluginServices services)
    {
        if (!_running) return;
        var previousOrder = _active.ToArray();
        var removed = previousOrder.Where(entry => !factories.Contains(entry.Factory)).ToArray();
        List<Exception> failures;
        using (previous.Enter())
            failures = Stop(removed);
        if (failures.Count == 0)
        {
            using var entered = candidate.Enter();
            try
            {
                Start(factories.Except(previousOrder.Select(entry => entry.Factory)), services);
                return;
            }
            catch (Exception error) { failures.Add(error); }
        }
        using (previous.Enter())
        {
            try { Start(removed.Select(entry => entry.Factory), services); }
            catch (Exception error) { failures.Add(error); }
        }
        if (failures.Count == 1) ExceptionDispatchInfo.Capture(failures[0]).Throw();
        throw new AggregateException("Game mechanic replacement failed.", failures);
    }

    private void Start(IEnumerable<Func<IGamePluginServices, IGameMechanicLifecycle>> factories, IGamePluginServices services)
    {
        var started = new List<ActiveMechanic>();
        try
        {
            foreach (var factory in factories.ToArray())
            {
                var entry = new ActiveMechanic(factory, factory(services));
                _active.Add(entry);
                started.Add(entry);
                entry.Instance.Activate();
            }
        }
        catch (Exception error)
        {
            var failures = Stop(started);
            if (failures.Count > 0)
                throw new AggregateException("Game mechanic activation and cleanup failed.", [error, .. failures]);
            throw;
        }
    }

    private List<Exception> Stop(IEnumerable<ActiveMechanic> mechanics)
    {
        var failures = new List<Exception>();
        var pending = new List<Task>();
        foreach (var entry in mechanics.Reverse())
        {
            _active.Remove(entry);
            try { entry.Instance.Suspend(); }
            catch (Exception error) { failures.Add(error); }
            if (entry.Instance is IGameSuspensionCleanup cleanup) pending.Add(cleanup.SuspensionCleanup);
        }
        if (!SuspensionCleanup.IsCompleted) pending.Add(SuspensionCleanup);
        if (pending.Count > 0) SuspensionCleanup = Task.WhenAll(pending);
        return failures;
    }

    private sealed record ActiveMechanic(Func<IGamePluginServices, IGameMechanicLifecycle> Factory, IGameMechanicLifecycle Instance);
}
