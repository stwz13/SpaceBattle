using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpaceBattle.Lib;

public sealed record BattleObservation(BattleOutcome? Progress, IReadOnlyList<BattleObservedItem> Items, bool Archived = false)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, JsonElement>? Sections { get; init; }
}
