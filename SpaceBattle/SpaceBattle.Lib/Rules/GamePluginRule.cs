using System.Text.Json;

namespace SpaceBattle.Lib;

public sealed class GamePluginRule(string name, JsonElement defaults, Action<JsonElement> validate)
{
    public string Name { get; } = !string.IsNullOrWhiteSpace(name) ? name : throw new ArgumentException("Expected rule name.", nameof(name));
    public JsonElement Defaults { get; } = defaults.Clone();
    public Action<JsonElement> Validate { get; } = validate ?? throw new ArgumentNullException(nameof(validate));
    public static string SettingsKey(string name) => "GamePlugins.Parameters." + name;
}
