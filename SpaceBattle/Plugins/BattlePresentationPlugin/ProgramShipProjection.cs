namespace SpaceBattle.Lib;

internal sealed class ProgramShipProjection(IBattleShipClassifier fleet)
{
    private readonly Dictionary<string, IProgramShipField> _fields = new(StringComparer.OrdinalIgnoreCase);

    public ProgramShipProjection(IBattleShipClassifier fleet, IEnumerable<IProgramShipField> fields) : this(fleet)
    {
        var names = new HashSet<string>(["id", "kind", "position", "direction", "fuel", "ammo"], StringComparer.OrdinalIgnoreCase);
        foreach (var field in fields)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(field.Name);
            if (!names.Add(field.Name)) throw new ArgumentException($"Duplicate ship field: {field.Name}");
            _fields.Add(field.Name, field);
        }
    }

    public ProgramShip[] Read(PlayerIdentity player, IGameItemStorage storage, IAuthorizationPolicy access)
        => storage.GetSnapshot()
            .Where(item => fleet.IsShip(item) && !BattleItemProperties.IsDestroyed(item) &&
                access.IsAllowed(player.PlayerId, FleetPermissions.ReadShipState, item))
            .Select(Project).OrderBy(ship => ship.Id, StringComparer.Ordinal).ToArray();

    private ProgramShip Project(IGameItem item) => new(
        (string)item.GetProperty(SerializationDependencies.IdProperty),
        (string)item.GetProperty(SerializationDependencies.KindProperty),
        BattleItemProperties.Read<Vector>(item, "Position")?.Coordinates.ToArray(),
        BattleItemProperties.Read<Angle>(item, "Direction")?.Numerator,
        BattleItemProperties.Read(item, "Fuel") as int?, BattleItemProperties.Read(item, "Ammo") as int?)
    {
        Fields = _fields.ToDictionary(pair => pair.Key, pair => pair.Value.Read(item).Clone())
    };
}
