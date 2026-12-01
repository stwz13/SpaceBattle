namespace SpaceBattle.Lib;

internal static class BattleItemProperties
{
    public static T? Read<T>(IGameItem item, string name) where T : class => Read(item, name) as T;

    public static object? Read(IGameItem item, string name)
    {
        try { return item.GetProperty(name); }
        catch (KeyNotFoundException) { return null; }
    }

    public static bool IsDestroyed(IGameItem item) => Read(item, nameof(IDestructible.Destroyed)) is true;
}
