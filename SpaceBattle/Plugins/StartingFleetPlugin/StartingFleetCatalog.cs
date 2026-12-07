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
    private readonly IReadOnlyDictionary<string, IStartingFleetValueType> _valueTypes;
    private readonly StartingFleetOptions _options;

    private StartingFleetCatalog(Catalog catalog, IEnumerable<string> battleKinds, IEnumerable<IStartingFleetValueType> valueTypes)
    {
        _catalog = catalog;
        _battleKinds = battleKinds.ToHashSet(StringComparer.Ordinal);
        _valueTypes = valueTypes.Prepend(new IntegerStartingFleetValueType()).ToDictionary(type => type.Tag, StringComparer.Ordinal);
        _options = new StartingFleetOptions(_valueTypes);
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
            foreach (var (property, constraint) in template.Adjustable ?? [])
            {
                if (!template.Properties.TryGetValue(property, out var baseline) || baseline.ValueKind != JsonValueKind.Object
                    || !baseline.TryGetProperty("type", out var type) || type.ValueKind != JsonValueKind.String
                    || !_valueTypes.TryGetValue(type.GetString()!, out var reader)
                    || !baseline.TryGetProperty("value", out var value))
                    throw new ArgumentException($"Invalid adjustable property '{name}.{property}'.");
                reader.Read(value, constraint);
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

    public static StartingFleetCatalog Load(string path, IEnumerable<string> battleKinds, IGameInputFacade input) =>
        Load(path, battleKinds, input, []);

    public static StartingFleetCatalog Load(string path, IEnumerable<string> battleKinds, IGameInputFacade input,
        IEnumerable<IStartingFleetValueType> valueTypes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(battleKinds);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(valueTypes);
        return Parse(GameInputCompatibility.WriteJson(GameInputFile.Read(path, input)), battleKinds, valueTypes);
    }

    internal static StartingFleetCatalog Parse(string json, IEnumerable<string> battleKinds,
        IEnumerable<IStartingFleetValueType> valueTypes) =>
        new(JsonSerializer.Deserialize<Catalog>(json, Json)
            ?? throw new JsonException("Expected a starting fleet catalog."), battleKinds, valueTypes);

    internal Selection Read(JsonElement value, GamePluginRuleContext? context = null)
    {
        var settings = value.Deserialize<SelectionInput>(Json);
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
        var initial = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        foreach (var (name, properties) in settings.Initial ?? [])
        {
            if (!selected.Contains(name) || properties is null)
                throw new ArgumentException($"Unknown initial settings for template '{name}'.");
            var fields = _options.For(Find(name), context);
            var decoded = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var (property, supplied) in properties)
            {
                if (!fields.TryGetValue(property, out var field))
                    throw new ArgumentException($"Starting property '{name}.{property}' is not adjustable in this game.");
                decoded.Add(property, field.Read(supplied, $"initial.{name}.{property}"));
            }
            initial.Add(name, decoded);
        }
        return new Selection(settings.Fleets, initial);
    }

    internal Dictionary<string, RuleParameterSchema> DescribeInitial(JsonElement selection, GamePluginRuleContext context)
    {
        var result = new Dictionary<string, RuleParameterSchema>(StringComparer.Ordinal);
        if (selection.ValueKind != JsonValueKind.Object || !selection.TryGetProperty("fleets", out var fleets)
            || fleets.ValueKind != JsonValueKind.Object) return result;

        var names = fleets.EnumerateObject().Where(fleet => fleet.Value.ValueKind == JsonValueKind.Array)
            .SelectMany(fleet => fleet.Value.EnumerateArray()).Where(item => item.ValueKind == JsonValueKind.String)
            .Select(item => item.GetString()!).Distinct(StringComparer.Ordinal);
        foreach (var name in names)
        {
            if (!_catalog.Templates.TryGetValue(name, out var template)) continue;
            var fields = _options.For(template, context);
            if (fields.Count > 0)
                result.Add(name, RuleParameterSchema.Object(name, fields.ToDictionary(pair => pair.Key, pair => pair.Value.Schema, StringComparer.Ordinal)));
        }
        return result;
    }

    internal Template Find(string name) => !string.IsNullOrWhiteSpace(name) && _catalog.Templates.TryGetValue(name, out var template)
        ? template : throw new ArgumentException($"Unknown fleet template '{name}'.");

    internal Spawn Seat(int index) => _catalog.Spawns[index];

    internal IEnumerable<KeyValuePair<string, IEnumerable<string>>> Schemas(Selection selection) =>
        selection.Fleets.Values.SelectMany(fleet => fleet).Select(Find).DistinctBy(template => template.Kind)
            .Select(template => KeyValuePair.Create(template.Kind, template.Properties.Keys.Concat(Managed)));

    internal sealed record Selection(Dictionary<string, string[]> Fleets, Dictionary<string, Dictionary<string, object>> Initial);
    private sealed record SelectionInput(Dictionary<string, string[]> Fleets, Dictionary<string, Dictionary<string, JsonElement>>? Initial);
    internal sealed record Template(string Kind, Dictionary<string, JsonElement> Properties, Dictionary<string, JsonElement>? Adjustable);
    internal sealed record Spawn(int X, int Y, int Step, int Direction);
    private sealed record Catalog(int MaxSize, Spawn[] Spawns, Dictionary<string, Template> Templates);
}
