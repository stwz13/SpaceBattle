namespace SpaceBattle.Lib;

internal static class ItemVelocity
{
    public static Vector Read(IGameItem item, IEnumerable<IItemSpeed> providers)
    {
        if (BattleItemProperties.Read<Vector>(item, nameof(IMoving.Velocity)) is { } stored) return stored;
        var speed = providers.Select(provider => provider.Read(item)).FirstOrDefault(value => value.HasValue)
            ?? (int)item.GetProperty("Speed");
        return VelocityCalculation.FromSpeedAndDirection(speed, (Angle)item.GetProperty("Direction"));
    }
}
