namespace SpaceBattle.Lib;

internal sealed class BattleModuleActivation(IGameScope scope, IEnumerable<BattleModuleHooks> modules)
{
    private readonly BattleModuleLifecycle[] _lifecycles = modules.Select(module => module.Lifecycle)
        .OfType<BattleModuleLifecycle>().ToArray();
    private bool _active;

    public void Activate()
    {
        if (_active || _lifecycles.Length == 0) return;

        using var entered = scope.Enter();
        _active = true;
        foreach (var lifecycle in _lifecycles)
            lifecycle.Activate.Execute();
    }

    public void Suspend()
    {
        if (!_active) return;

        using var entered = scope.Enter();
        _active = false;
        foreach (var lifecycle in _lifecycles.Reverse())
            lifecycle.Suspend.Execute();
    }
}
