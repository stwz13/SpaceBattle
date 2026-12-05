namespace SpaceBattle.Lib;

internal sealed class WorldMovement(
    IReadOnlyList<WorldMovementRule> automatic,
    Func<string, IGameItem, ICommand> create,
    Action<Action> recover)
{
    private readonly HashSet<IGameItem> _active = new(ReferenceEqualityComparer.Instance);

    public bool IsActive(IGameItem item) => _active.Contains(item);
    public void Start(IGameItem item) => _active.Add(item);
    public void Stop(IGameItem item) => _active.Remove(item);

    public void SetActive(IGameItem item, bool active, ITransactionUndo? undo)
    {
        if (_active.Contains(item) == active)
            return;

        undo?.Record(active ? () => Stop(item) : () => Start(item));
        if (active)
            Start(item);
        else
            Stop(item);
    }

    public void Advance(IReadOnlyCollection<IGameItem> items, Func<IGameItem, bool> hasPath)
    {
        _active.IntersectWith(items.Where(item => !BattleItemProperties.IsDestroyed(item)));
        foreach (var item in items)
        {
            if (BattleItemProperties.IsDestroyed(item) || hasPath(item))
                continue;

            var selected = automatic.FirstOrDefault(rule => rule.Applies(item));
            if (selected is null && !_active.Contains(item))
                continue;

            var succeeded = false;
            recover(() =>
            {
                create(selected?.Action ?? "Movement", item).Execute();
                succeeded = true;
            });
            if (!succeeded)
            {
                Stop(item);
                selected?.OnFailure?.Invoke(item);
            }
        }
    }
}
