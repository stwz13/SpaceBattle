using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpaceBattle.Lib;

public sealed class StartingFleetCatalog
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
    };

    private readonly Catalog _catalog;
    private readonly HashSet<string> _battleKinds;

    private StartingFleetCatalog(Catalog catalog, IEnumerable<string> battleKinds)
    {
        _catalog = catalog;
        _battleKinds = battleKinds.ToHashSet(StringComparer.Ordinal);
        if (catalog.MaxSize < 1 || catalog.Spawns is not { Length: 2 } || catalog.Templates is not { Count: > 0 }
            || catalog.Spawns.Any(spawn => spawn is null || spawn.Step == 0 ||
                spawn.Y + (catalog.MaxSize - 1L) * spawn.Step is < int.MinValue or > int.MaxValue)
            || catalog.Spawns.Select(spawn => spawn.X).Distinct().Count() != 2)
            throw new ArgumentException("Invalid starting fleet catalog.");
        foreach (var (name, template) in catalog.Templates)
        {
            if (string.IsNullOrWhiteSpace(name) || template is null || string.IsNullOrWhiteSpace(template.Kind)
                || template.Properties is null || template.Properties.Keys.Any(Reserved.Contains))
                throw new ArgumentException($"Invalid fleet template '{name}'.");
            foreach (var (property, range) in template.Adjustable ?? [])
            {
                if (range is null || range.Min < 0 || range.Min > range.Max
                    || !template.Properties.TryGetValue(property, out var baseline) || baseline.ValueKind != JsonValueKind.Object
                    || !baseline.TryGetProperty("type", out var type) || type.ValueKind != JsonValueKind.String
                    || type.GetString() != "int" || !baseline.TryGetProperty("value", out var value)
                    || value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var number)
                    || number < range.Min || number > range.Max)
                    throw new ArgumentException($"Invalid adjustable property '{name}.{property}'.");
            }
        }
        foreach (var kind in catalog.Templates.Values.GroupBy(template => template.Kind, StringComparer.Ordinal))
        {
            var first = kind.First().Properties.Keys.ToHashSet(StringComparer.Ordinal);
            if (kind.Any(template => !first.SetEquals(template.Properties.Keys)))
                throw new ArgumentException($"Templates for '{kind.Key}' must have the same snapshot properties.");
        }
    }

    internal const string Owner = "Owner";
    internal const string Position = nameof(IMoving.Position);
    internal const string Direction = nameof(IRotating.Direction);
    internal const string Destroyed = nameof(IDestructible.Destroyed);
    private static readonly string[] Managed = [Owner, Position, Direction, Destroyed];
    private static readonly string[] Reserved = [..Managed, SerializationDependencies.IdProperty, SerializationDependencies.KindProperty];

    public static string DefaultPath => Path.Combine(AppContext.BaseDirectory, "Config", "StartingFleets.json");

    public static StartingFleetCatalog Load(string path, IEnumerable<string> battleKinds) => Load(path, battleKinds, GameInputFacade.Default);

    public static StartingFleetCatalog Load(string path, IEnumerable<string> battleKinds, IGameInputFacade input)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(battleKinds);
        ArgumentNullException.ThrowIfNull(input);
        return new StartingFleetCatalog(JsonSerializer.Deserialize<Catalog>(GameInputCompatibility.WriteJson(GameInputFile.Read(path, input)), Json)
            ?? throw new JsonException("Expected a starting fleet catalog."), battleKinds);
    }

    internal Selection Read(JsonElement value)
    {
        var settings = value.Deserialize<Selection>(Json);
        if (settings?.Fleets is not { Count: 2 } || settings.Fleets.Keys.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Starting fleets require two distinct participants.");
        foreach (var (player, fleet) in settings.Fleets)
        {
            if (fleet is null || fleet.Length == 0 || fleet.Length > _catalog.MaxSize)
                throw new ArgumentException($"Invalid fleet size for '{player}'.");
            var templates = fleet.Select(Find).ToArray();
            if (!templates.Any(template => _battleKinds.Contains(template.Kind)))
                throw new ArgumentException($"The fleet of '{player}' needs a ship that participates in battle.");
        }

        var selected = settings.Fleets.Values.SelectMany(fleet => fleet).ToHashSet(StringComparer.Ordinal);
        foreach (var (name, properties) in settings.Initial ?? [])
        {
            if (!selected.Contains(name) || properties is null)
                throw new ArgumentException($"Unknown initial settings for template '{name}'.");
            var adjustable = Find(name).Adjustable ?? [];
            if (properties.Any(property => !adjustable.TryGetValue(property.Key, out var range)
                || property.Value < range.Min || property.Value > range.Max))
                throw new ArgumentException($"An initial setting is outside the allowed range for '{name}'.");
        }
        return settings;
    }

    internal Template Find(string name) => !string.IsNullOrWhiteSpace(name) && _catalog.Templates.TryGetValue(name, out var template)
        ? template : throw new ArgumentException($"Unknown fleet template '{name}'.");

    internal Spawn Seat(int index) => _catalog.Spawns[index];

    internal IEnumerable<KeyValuePair<string, IEnumerable<string>>> Schemas(Selection selection) =>
        selection.Fleets.Values.SelectMany(fleet => fleet).Select(Find).DistinctBy(template => template.Kind)
            .Select(template => KeyValuePair.Create(template.Kind, template.Properties.Keys.Concat(Managed)));

    internal sealed record Selection(Dictionary<string, string[]> Fleets, Dictionary<string, Dictionary<string, int>>? Initial);
    internal sealed record Template(string Kind, Dictionary<string, JsonElement> Properties, Dictionary<string, Range>? Adjustable);
    internal sealed record Range(int Min, int Max);
    internal sealed record Spawn(int X, int Y, int Step, int Direction);
    private sealed record Catalog(int MaxSize, Spawn[] Spawns, Dictionary<string, Template> Templates);
}
