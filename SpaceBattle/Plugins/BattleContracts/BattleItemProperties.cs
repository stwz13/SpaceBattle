namespace SpaceBattle.Lib;

public static class BattleItemProperties
{
    public static T? Read<T>(IGameItem item, string name) where T : class => GameItemProperties.Read<T>(item, name);

    public static object? Read(IGameItem item, string name) => GameItemProperties.Read(item, name);

    public static bool IsDestroyed(IGameItem item) => Read(item, nameof(IDestructible.Destroyed)) is true;
}
