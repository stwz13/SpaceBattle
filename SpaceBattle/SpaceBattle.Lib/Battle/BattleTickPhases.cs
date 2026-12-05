namespace SpaceBattle.Lib;

internal sealed class BattleTickPhases(IBattleExecutionProgress progress, IBattleShipClassifier ships,
    BattleRuleSet rules, BattleTickRules tickRules, WorldMovement movement, Func<Func<IGameItem, bool>> hasRecordedMovement,
    IProjectileLifecycle projectiles, Action draw, Action finish)
{
    private readonly IBattleExecutionProgress _progress = progress ?? throw new ArgumentNullException(nameof(progress));
    private readonly IBattleShipClassifier _ships = ships ?? throw new ArgumentNullException(nameof(ships));
    private readonly BattleRuleSet _rules = rules ?? throw new ArgumentNullException(nameof(rules));
    private readonly BattleTickRules _tickRules = tickRules ?? throw new ArgumentNullException(nameof(tickRules));
    private readonly WorldMovement _movement = movement ?? throw new ArgumentNullException(nameof(movement));
    private readonly Func<Func<IGameItem, bool>> _hasRecordedMovement =
        hasRecordedMovement ?? throw new ArgumentNullException(nameof(hasRecordedMovement));
    private readonly IProjectileLifecycle _projectiles = projectiles ?? throw new ArgumentNullException(nameof(projectiles));
    private readonly Action _draw = draw ?? throw new ArgumentNullException(nameof(draw));
    private readonly Action _finish = finish ?? throw new ArgumentNullException(nameof(finish));

    public void Prepare(IReadOnlyCollection<IGameItem> items)
    {
        _progress.Observe(items.Where(_ships.IsShip));
        if (!_progress.IsInProgress) return;
        _rules.BeforeMovement(items);
        _tickRules.Prepare(items);
    }

    public void Advance(IReadOnlyCollection<IGameItem> items)
    {
        if (!_progress.IsInProgress) return;
        var hasRecordedMovement = _hasRecordedMovement();
        _movement.Advance(items, item => hasRecordedMovement(item) || _projectiles.HasExpired(item));
    }

    public void Complete(IReadOnlyCollection<IGameItem> items)
    {
        if (_progress.IsInProgress)
        {
            _tickRules.Complete(items);
            _projectiles.CompleteTick(items);
        }
        _progress.Observe(items.Where(_ships.IsShip));
        if (_progress.IsInProgress && _rules.RequestsDraw()) _draw();
        if (!_progress.Current.IsFinished) return;

        foreach (var item in items) _movement.Stop(item);
        _finish();
    }
}
