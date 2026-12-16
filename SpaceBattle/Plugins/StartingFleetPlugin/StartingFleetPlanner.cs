using System.Text.Json;
using System.Collections.ObjectModel;

namespace SpaceBattle.Lib;

public sealed class StartingFleetPlanner(StartingFleetCatalog catalog, IFleetPrototypeFactory prototypes) : IStartingFleetPlanner
{
    private readonly StartingFleetCatalog _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));

    private readonly IFleetPrototypeFactory _prototypes = prototypes ?? throw new ArgumentNullException(nameof(prototypes));

    public StartingFleetPlanner(StartingFleetCatalog catalog) : this(catalog, new FleetPrototypeFactory()) { }

    public void Validate(JsonElement value) => _ = _catalog.Read(value);

    public void ValidateRoster(JsonElement value, IReadOnlyList<string> participants) => ReadForRoster(value, participants);

    public IEnumerable<KeyValuePair<string, IEnumerable<string>>> Schemas(JsonElement value) =>
        _catalog.Schemas(_catalog.Read(value));

    public IReadOnlyList<StartingFleetItem> Build(JsonElement value, IReadOnlyList<string> participants, IValueCodec values)
    {
        var selection = ReadForRoster(value, participants);
        return participants.SelectMany((player, seat) => selection.Fleets[player]
            .Select((name, slot) => BuildItem(selection, name, player, seat, slot, values))).ToArray();
    }

    private StartingFleetCatalog.Selection ReadForRoster(JsonElement value, IReadOnlyList<string> participants)
    {
        ArgumentNullException.ThrowIfNull(participants);
        var settings = _catalog.Read(value);
        if (!participants.ToHashSet(StringComparer.Ordinal).SetEquals(settings.Fleets.Keys))
            throw new ArgumentException("Starting fleets must match the lobby participants.");
        return settings;
    }

    private StartingFleetItem BuildItem(StartingFleetCatalog.Selection selection, string name,
        string player, int seat, int slot, IValueCodec values)
    {
        var template = _catalog.Find(name);
        var properties = _prototypes.Instantiate(template.Kind, new ReadOnlyDictionary<string, JsonElement>(template.Properties), values);
        if (selection.Initial.TryGetValue(name, out var initial))
            foreach (var (key, value) in initial) properties[key] = value;
        if (selection.Overrides.TryGetValue((player, slot + 1), out var overrides))
            foreach (var (key, value) in overrides) properties[key] = value;
        var spawn = _catalog.Seat(seat);
        properties.Add(StartingFleetCatalog.Owner, player);
        properties.Add(StartingFleetCatalog.Position, new Vector(spawn.X, checked((int)(spawn.Y + (long)slot * spawn.Step))));
        properties.Add(StartingFleetCatalog.Direction, new Angle(spawn.Direction));
        properties.Add(StartingFleetCatalog.Destroyed, false);
        return new StartingFleetItem(template.Kind, $"fleet-{seat + 1}-{slot + 1}", new ReadOnlyDictionary<string, object>(properties));
    }
}
