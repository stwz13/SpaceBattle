namespace SpaceBattle.Lib;

internal sealed class BattleMovementHistory(
    IGameItemStorage storage, WorldMovementSegments segments, WorldMovement movement,
    ProjectileLifetime projectiles, SavedBattleMotion restored)
{
    private SavedBattleMotion _restored = restored;

    public SavedBattleMotion Save()
    {
        var items = storage.GetSnapshot();
        var paths = _restored.Segments.Concat(segments.Pending
            .SelectMany(entry => entry.Value.Select(path => SavedMovement.From(entry.Key, path)))).ToArray();
        var active = _restored.Active.Concat(items.Where(movement.IsActive).Select(ItemId))
            .Distinct(StringComparer.Ordinal).ToArray();
        var ages = _restored.ProjectileAges.ToDictionary(StringComparer.Ordinal);
        foreach (var item in items.Where(ProjectileLifetime.IsFlying))
        {
            var age = projectiles.GetAge(item);
            if (age > 0)
                ages[ItemId(item)] = age;
        }
        return new SavedBattleMotion(paths, active, ages);
    }

    public void Restore()
    {
        if (_restored.Segments.Count == 0 && _restored.Active.Count == 0 && _restored.ProjectileAges.Count == 0)
            return;

        var items = storage.GetSnapshot().ToDictionary(ItemId, StringComparer.Ordinal);
        foreach (var path in _restored.Segments)
        {
            if (items.TryGetValue(path.ItemId, out var item))
                segments.Record(item, new Vector(path.StartX, path.StartY), new Vector(path.EndX, path.EndY));
        }

        foreach (var id in _restored.Active)
        {
            if (items.TryGetValue(id, out var item))
                movement.Start(item);
        }
        foreach (var (id, age) in _restored.ProjectileAges)
        {
            if (items.TryGetValue(id, out var item) && ProjectileLifetime.IsFlying(item))
                projectiles.RestoreAge(item, age);
        }
        _restored = SavedBattleMotion.Empty;
    }

    internal static string ItemId(IGameItem item) => (string)item.GetProperty(SerializationDependencies.IdProperty);
}

internal sealed record SavedMovement(string ItemId, int StartX, int StartY, int EndX, int EndY)
{
    public static SavedMovement From(IGameItem item, MovementSegment path) =>
        new(BattleMovementHistory.ItemId(item),
            path.StartX, path.StartY, path.EndX, path.EndY);
}
