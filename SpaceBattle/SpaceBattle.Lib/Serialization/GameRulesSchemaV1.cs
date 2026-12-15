namespace SpaceBattle.Lib;

internal sealed class GameRulesSchemaV1(IEnumerable<IGameRuleSection> sections) : IGameRulesSchema
{
    private readonly IReadOnlyDictionary<string, IGameRuleSection> _sections =
        (sections ?? throw new ArgumentNullException(nameof(sections))).ToDictionary(s => s.Name, StringComparer.Ordinal);

    public int Version => 1;

    public IReadOnlyDictionary<string, object?> Normalize(IReadOnlyDictionary<string, object?> document)
    {
        var result = new Dictionary<string, object?>(document, StringComparer.Ordinal);
        result.Remove("schemaVersion");
        var parameters = result.TryGetValue("parameters", out var raw)
            ? new Dictionary<string, object?>(Fields(raw), StringComparer.Ordinal)
            : new Dictionary<string, object?>(StringComparer.Ordinal);
        if (result.Remove("sections", out var extra))
        {
            foreach (var (name, value) in Fields(extra))
            {
                if (!_sections.TryGetValue(name, out var reader))
                    throw new FormatException($"Unknown game rule section '{name}'.");
                foreach (var (key, parameter) in reader.Expand(value))
                    if (!parameters.TryAdd(key, parameter))
                        throw new FormatException($"Duplicate game parameter '{key}'.");
            }
        }
        result["parameters"] = parameters;
        return result;
    }

    private static IReadOnlyDictionary<string, object?> Fields(object? value) =>
        value as IReadOnlyDictionary<string, object?> ?? throw new FormatException("Expected a rule section object.");
}
