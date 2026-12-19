using System.Globalization;

namespace SpaceBattle.Lib;

public sealed class GameInputFacade : IGameInputFacade
{
    public static IGameInputFacade Default { get; } = new GameInputFacade([new JsonGameInputReader()]);
    private readonly IReadOnlyDictionary<string, IGameInputFormatReader> _readers;

    private readonly IReadOnlyDictionary<int, IGameRulesSchema> _schemas;

    public GameInputFacade(IEnumerable<IGameInputFormatReader> readers) : this(readers, [], []) { }

    public GameInputFacade(IEnumerable<IGameInputFormatReader> readers, IEnumerable<IGameRulesSchema> schemas,
        IEnumerable<IGameRuleSection> sections)
    {
        ArgumentNullException.ThrowIfNull(readers);
        ArgumentNullException.ThrowIfNull(schemas);
        _schemas = schemas.Append(new GameRulesSchemaV1(sections)).ToDictionary(schema => schema.Version);
        _readers = readers.ToDictionary(reader => reader.Format, StringComparer.OrdinalIgnoreCase);
    }

    public bool Supports(string format) => _readers.ContainsKey(format);

    public IReadOnlyDictionary<string, object?> ReadDocument(string content, string? format = null)
    {
        format ??= "json";
        if (!_readers.TryGetValue(format, out var reader)) throw new FormatException($"Unsupported game input format '{format}'.");
        return reader.Read(content);
    }

    public GameRulesInput ReadRules(string content, string? format = null)
    {
        var root = NormalizeRules(ReadDocument(content, format));
        if (!root.ContainsKey("plugins") && !root.ContainsKey("availableActions")
            && root.GetValueOrDefault("actions") is not IReadOnlyDictionary<string, object?>
            && root.GetValueOrDefault("parameters") is not IReadOnlyDictionary<string, object?>)
            return new GameRulesInput(Actions(root), Empty);
        if (root.Keys.Any(key => key is not ("actions" or "parameters" or "plugins" or "availableActions")))
            throw new FormatException("Unknown field in game rules.");
        return new GameRulesInput(Actions(OptionalObject(root, "actions")), OptionalObject(root, "parameters"))
        {
            Plugins = root.TryGetValue("plugins", out var plugins) ? Names(plugins) : [],
            AvailableActions = root.TryGetValue("availableActions", out var actions) ? Names(actions) : null,
        };
    }

    private IReadOnlyDictionary<string, object?> NormalizeRules(IReadOnlyDictionary<string, object?> root)
    {
        // A list here can be a legacy action literally named "schemaVersion".
        if (!root.TryGetValue("schemaVersion", out var version) || version is IReadOnlyList<object?>) return root;
        if (Integer(version, "schemaVersion") is { } number && _schemas.TryGetValue(number, out var schema))
            return schema.Normalize(root);
        throw new FormatException("Unsupported game rules schema version.");
    }

    public GameItemInput ReadItem(string content, string? format = null) => Item(ReadDocument(content, format));

    public IReadOnlyDictionary<string, ItemFieldInput> ReadItemKind(string content, string? format = null) =>
        ReadDocument(content, format).ToDictionary(field => field.Key, field => Field(Object(field.Value)), StringComparer.Ordinal);

    public GameSnapshotInput ReadSnapshot(string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var (format, body) = SnapshotDocumentFormat.Read(content);
        var root = ReadDocument(body, format);
        var value = root.GetValueOrDefault("extensions");
        var extensions = value as IReadOnlyDictionary<string, object?>;
        if (value is not null && extensions is null)
            throw new FormatException("Snapshot 'extensions' must be an object.");
        return new GameSnapshotInput(Text(root, "gameId"), Array(root.GetValueOrDefault("items")).Select(value => Item(Object(value))).ToArray(),
            Array(root.GetValueOrDefault("commands")), extensions);
    }

    private static readonly IReadOnlyDictionary<string, object?> Empty = new Dictionary<string, object?>(StringComparer.Ordinal);

    private static GameItemInput Item(IReadOnlyDictionary<string, object?> fields) =>
        new(Text(fields, "id"), Text(fields, "kind"), fields.GetValueOrDefault("properties") is { } properties ? Object(properties) : Empty);

    private static ItemFieldInput Field(IReadOnlyDictionary<string, object?> values)
    {
        var fields = values.ToDictionary(field => field.Key, field => field.Value, StringComparer.OrdinalIgnoreCase);
        return new(fields.GetValueOrDefault("default"), Flag(fields, "required"), Flag(fields, "snapshot"), Integer(fields.GetValueOrDefault("minimum"), "minimum"));
    }

    private static bool Flag(IReadOnlyDictionary<string, object?> fields, string name)
    {
        if (!fields.TryGetValue(name, out var value)) return false;
        return value is bool flag ? flag : throw new FormatException($"'{name}' must be a boolean.");
    }

    private static int? Integer(object? value, string name)
    {
        if (value is null) return null;
        if (value is int integer) return integer;
        if (value is GameInputNumber number && int.TryParse(number.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
            return parsed;
        throw new FormatException($"'{name}' must be an integer.");
    }

    private static string[] Names(object? value) => Array(value).Select(entry =>
        entry as string ?? throw new FormatException("Expected a list of names.")).ToArray();

    private static Dictionary<string, string[]> Actions(IReadOnlyDictionary<string, object?> fields) =>
        fields.ToDictionary(field => field.Key, field => Array(field.Value).Select(step => step as string
            ?? throw new FormatException("Rule steps must be strings.")).ToArray(), StringComparer.Ordinal);

    private static IReadOnlyDictionary<string, object?> OptionalObject(IReadOnlyDictionary<string, object?> fields, string name) =>
        fields.TryGetValue(name, out var value) ? Object(value) : Empty;

    private static IReadOnlyDictionary<string, object?> Object(object? value) =>
        value as IReadOnlyDictionary<string, object?> ?? throw new FormatException("Expected an input object.");

    private static IReadOnlyList<object?> Array(object? value) => value as IReadOnlyList<object?> ?? throw new FormatException("Expected an input array.");

    private static string Text(IReadOnlyDictionary<string, object?> fields, string name) =>
        fields.GetValueOrDefault(name) as string ?? throw new MessageFormatException($"The input has no string '{name}' field.");
}
