namespace SpaceBattle.Lib;

internal sealed class BattleMovementHistory(
    IGameItemStorage storage, WorldMovementSegments segments, WorldMovement movement,
    IProjectileFlightState projectiles, SavedBattleMotion restored)
{
    private SavedBattleMotion _restored = restored;

    public SavedBattleMotion Save()
    {
        var items = storage.GetSnapshot();
        var paths = _restored.Segments.Concat(segments.Pending
            .Select(entry => SavedMovement.From(entry.Item, entry.Segment))).ToArray();
        var active = _restored.Active.Concat(items.Where(movement.IsActive).Select(ItemId))
            .Distinct(StringComparer.Ordinal).ToArray();
        var ages = _restored.ProjectileAges.ToDictionary(StringComparer.Ordinal);
        foreach (var item in items.Where(projectiles.IsFlying))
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
        segments.Restore(_restored.Segments.Where(path => items.ContainsKey(path.ItemId))
            .Select(path => (items[path.ItemId],
                new MovementSegment(new Vector(path.StartX, path.StartY), new Vector(path.EndX, path.EndY)))).ToArray());

        foreach (var id in _restored.Active)
        {
            if (items.TryGetValue(id, out var item))
                movement.Start(item);
        }
        foreach (var (id, age) in _restored.ProjectileAges)
        {
            if (items.TryGetValue(id, out var item) && projectiles.IsFlying(item))
                projectiles.RestoreAge(item, age);
        }
        _restored = SavedBattleMotion.Empty;
    }

    internal static string ItemId(IGameItem item) => (string)item.GetProperty(SerializationDependencies.IdProperty);
}
