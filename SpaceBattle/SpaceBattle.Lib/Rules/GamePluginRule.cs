using System.Text.Json;

namespace SpaceBattle.Lib;

public sealed class GamePluginRule(string name, JsonElement defaults, Action<JsonElement> validate)
{
    private readonly Func<GamePluginRuleContext, JsonElement, RuleParameterSchema>? _describe;
    private readonly Action<JsonElement, GamePluginRuleContext>? _validateComposed;

    public string Name { get; } = !string.IsNullOrWhiteSpace(name) ? name : throw new ArgumentException("Expected rule name.", nameof(name));
    public GamePluginRule(string name, Action<JsonElement> validate) : this(name, default, validate) { }

    public GamePluginRule(string name, RuleParameterSchema schema, JsonElement defaults = default,
        Action<JsonElement>? validate = null,
        Func<GamePluginRuleContext, JsonElement, RuleParameterSchema>? describe = null,
        Action<JsonElement, GamePluginRuleContext>? validateComposed = null)
        : this(name, EffectiveDefault(schema, defaults),
            value =>
            {
                schema.Validate(value, name);
                validate?.Invoke(value);
            })
    {
        Schema = schema;
        _describe = describe;
        _validateComposed = validateComposed;
    }

    public JsonElement Defaults { get; } = defaults.ValueKind == JsonValueKind.Undefined ? defaults : defaults.Clone();
    public Action<JsonElement> Validate { get; } = validate ?? throw new ArgumentNullException(nameof(validate));
    public RuleParameterSchema? Schema { get; }

    public GamePluginRuleDescription Description() => new(Name, Defaults, Schema);

    internal GamePluginRuleDescription Description(GamePluginRuleContext context, JsonElement value) =>
        new(Name, Defaults, _describe?.Invoke(context, value) ?? Schema);

    internal void ValidateIn(JsonElement value, GamePluginRuleContext context)
    {
        if (value.ValueKind == JsonValueKind.Undefined && Schema?.Required != true) return;
        Validate(value);
        _validateComposed?.Invoke(value, context);
    }

    internal void ValidateProposal(JsonElement value, GamePluginRuleContext context)
    {
        if (value.ValueKind != JsonValueKind.Undefined) ValidateIn(value, context);
        else if (_validateComposed is not null || Schema?.Required == true) ValidateIn(Defaults, context);
    }

    private static JsonElement EffectiveDefault(RuleParameterSchema schema, JsonElement defaults)
    {
        ArgumentNullException.ThrowIfNull(schema);
        return defaults.ValueKind == JsonValueKind.Undefined ? schema.DefaultValue : defaults;
    }

    public static string SettingsKey(string name) => "GamePlugins.Parameters." + name;
}
