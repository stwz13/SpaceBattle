namespace SpaceBattle.Lib;

internal sealed class BattleTickPhases(IBattleExecutionProgress progress, BattleOutcomeRule outcome,
    WorldMovement movement, Func<Func<IGameItem, bool>> hasRecordedMovement, IProjectileLifecycle projectiles,
    Action<IReadOnlyCollection<IGameItem>> prepare, Action<IReadOnlyCollection<IGameItem>> complete)
{
    private readonly IBattleExecutionProgress _progress = progress ?? throw new ArgumentNullException(nameof(progress));
    private readonly BattleOutcomeRule _outcome = outcome ?? throw new ArgumentNullException(nameof(outcome));
    private readonly WorldMovement _movement = movement ?? throw new ArgumentNullException(nameof(movement));
    private readonly Func<Func<IGameItem, bool>> _hasRecordedMovement =
        hasRecordedMovement ?? throw new ArgumentNullException(nameof(hasRecordedMovement));
    private readonly IProjectileLifecycle _projectiles = projectiles ?? throw new ArgumentNullException(nameof(projectiles));
    private readonly Action<IReadOnlyCollection<IGameItem>> _prepare = prepare ?? throw new ArgumentNullException(nameof(prepare));
    private readonly Action<IReadOnlyCollection<IGameItem>> _complete = complete ?? throw new ArgumentNullException(nameof(complete));

    public void Prepare(IReadOnlyCollection<IGameItem> items)
    {
        _outcome.Observe(items);
        if (_progress.IsInProgress) _prepare(items);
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
            _complete(items);
            _projectiles.CompleteTick(items);
        }
        _outcome.Complete(items);
    }
}
