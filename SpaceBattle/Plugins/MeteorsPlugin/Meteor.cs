using SpaceBattle.Lib;

namespace SpaceBattle.Meteors;

internal static class Meteor
{
    public const string Kind = "Meteor";
    public const string SpawnX = "SpawnX";
    public const string SpawnTicks = "SpawnTicks";
    public static string[] Properties => [nameof(IMoving.Position), nameof(IMoving.Velocity), nameof(IRotating.Direction),
        nameof(IDestructible.Destroyed), SpawnX, SpawnTicks];

    public static bool IsMeteor(IGameItem item) => BattleItemProperties.Read<string>(item, SerializationDependencies.KindProperty) == Kind;
    public static bool IsActive(IGameItem item) => IsMeteor(item) && !BattleItemProperties.IsDestroyed(item);
}
