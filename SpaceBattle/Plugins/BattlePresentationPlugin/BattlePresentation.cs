using System.Text.Json;
using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

internal static class BattlePresentation
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    internal static BattleObservation State(IGameItemStorage storage, BattleOutcome? outcome) =>
        new(outcome, storage.GetSnapshot().Select(ReadItem).OfType<BattleObservedItem>()
            .OrderBy(item => item.Id, StringComparer.Ordinal).ToArray());

    internal static JsonObject? ProgramTurn(PlayerIdentity player, ProgramShipProjection projection,
        IGameItemStorage storage, IAuthorizationPolicy access)
    {
        var ships = projection.Read(player, storage, access);
        return ships.Length == 0 ? null : new JsonObject { ["ships"] = JsonSerializer.SerializeToNode(ships, Json) };
    }

    private static BattleObservedItem? ReadItem(IGameItem item)
    {
        var id = BattleItemProperties.Read<string>(item, SerializationDependencies.IdProperty);
        var kind = BattleItemProperties.Read<string>(item, SerializationDependencies.KindProperty);
        if (id is null || kind is null) return null;
        return new BattleObservedItem(id, kind, BattleItemProperties.Read<string>(item, "Owner"),
            BattleItemProperties.Read<Vector>(item, "Position")?.Coordinates.ToArray(),
            BattleItemProperties.Read<Angle>(item, "Direction")?.Numerator, BattleItemProperties.IsDestroyed(item));
    }
}
