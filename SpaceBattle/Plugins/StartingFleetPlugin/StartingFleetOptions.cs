using System.Text.Json;

namespace SpaceBattle.Lib;

internal sealed class StartingFleetOptions(IReadOnlyDictionary<string, IStartingFleetValueType> valueTypes)
{
    internal sealed record Field(RuleParameterSchema Schema, Func<JsonElement, string, object> Read);

    public Dictionary<string, Field> For(StartingFleetCatalog.Template template, GamePluginRuleContext? context)
    {
        var fields = new Dictionary<string, Field>(StringComparer.Ordinal);
        foreach (var (name, baseline) in template.Properties)
        {
            if (baseline.ValueKind != JsonValueKind.Object || !baseline.TryGetProperty("type", out var type)
                || type.ValueKind != JsonValueKind.String || !baseline.TryGetProperty("value", out var value)) continue;
            var tag = type.GetString()!;
            var declared = context?.StartingProperty(template.Kind, name);
            if (declared?.Matches(tag, value) != true) declared = null;
            var field = template.Adjustable?.TryGetValue(name, out var constraint) == true
                ? Combine(name, tag, constraint, declared)
                : declared is null ? null : new Field(declared.Schema, declared.Read);
            if (field is not null)
                fields.Add(name, field with { Schema = field.Schema with { Required = false, DefaultValue = value } });
        }
        return fields;
    }

    private Field? Combine(string name, string tag, JsonElement constraint, GamePluginInitialProperty? declared)
    {
        var valueType = valueTypes[tag];
        if (tag == "int")
        {
            var legacy = IntegerStartingFleetValueType.Describe(name, constraint);
            var label = declared?.Schema.Label ?? name;
            var min = Math.Max(legacy.Minimum!.Value, declared?.Schema.Minimum ?? int.MinValue);
            var max = Math.Min(legacy.Maximum!.Value, declared?.Schema.Maximum ?? int.MaxValue);
            if (min > max) return null;
            var schema = RuleParameterSchema.Integer(label, min, max) with
            {
                Unit = declared?.Schema.Unit,
                Description = declared?.Schema.Description
            };
            return new Field(schema, (value, path) =>
            {
                schema.Validate(value, path);
                return value.GetInt32();
            });
        }
        return new Field(RuleParameterSchema.Json(declared?.Schema.Label ?? name), (value, path) =>
        {
            if (declared is not null) _ = declared.Read(value, path);
            return valueType.Read(value, constraint);
        });
    }
}
