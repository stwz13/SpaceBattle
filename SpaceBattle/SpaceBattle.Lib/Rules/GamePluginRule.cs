using System.Text.Json;

namespace SpaceBattle.Lib;

public sealed class GamePluginRule(string name, JsonElement defaults, Action<JsonElement> validate)
{
    public Action<JsonElement, IReadOnlyList<IGameRuleComponent>> ValidateComposition { get; init; } = (_, _) => { };
    public const string ComponentsKey = "GamePlugins.RuleComponents";

    public string Name { get; } = !string.IsNullOrWhiteSpace(name) ? name : throw new ArgumentException("Expected rule name.", nameof(name));
    public GamePluginRule(string name, Action<JsonElement> validate) : this(name, default, validate) { }

    public JsonElement Defaults { get; } = defaults.ValueKind == JsonValueKind.Undefined ? defaults : defaults.Clone();
    public Action<JsonElement> Validate { get; } = validate ?? throw new ArgumentNullException(nameof(validate));
    public static string SettingsKey(string name) => "GamePlugins.Parameters." + name;
}
