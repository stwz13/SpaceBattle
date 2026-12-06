namespace SpaceBattle.Lib;

internal sealed class ProgramShipProjection(IBattleShipClassifier fleet)
{
    public ProgramShip[] Read(PlayerIdentity player, IGameItemStorage storage, IAuthorizationPolicy access)
        => storage.GetSnapshot()
            .Where(item => fleet.IsShip(item) && !BattleItemProperties.IsDestroyed(item) &&
                access.IsAllowed(player.PlayerId, FleetPermissions.ReadShipState, item))
            .Select(Project).OrderBy(ship => ship.Id, StringComparer.Ordinal).ToArray();

    private static ProgramShip Project(IGameItem item) => new(
        (string)item.GetProperty(SerializationDependencies.IdProperty),
        (string)item.GetProperty(SerializationDependencies.KindProperty),
        BattleItemProperties.Read<Vector>(item, "Position")?.Coordinates.ToArray(),
        BattleItemProperties.Read<Angle>(item, "Direction")?.Numerator,
        BattleItemProperties.Read(item, "Fuel") as int?, BattleItemProperties.Read(item, "Ammo") as int?);
}
