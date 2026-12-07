using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpaceBattle.Lib;

public sealed record GamePluginRuleDescription(string Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] JsonElement Defaults,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] RuleParameterSchema? Schema);
