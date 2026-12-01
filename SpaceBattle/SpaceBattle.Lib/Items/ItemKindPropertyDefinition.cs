using System.Text.Json;

namespace SpaceBattle.Lib;

public sealed record ItemKindPropertyDefinition(JsonElement? Default, bool Required, bool Snapshot, int? Minimum);
