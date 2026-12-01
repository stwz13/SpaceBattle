using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

/// <summary>Optional operations invoked on the game thread. A draw is considered after collision results.</summary>
public sealed record BattleRuleHooks(
    Action<BattleProgress>? Activate = null,
    Action? Suspend = null,
    Action<IReadOnlyCollection<IGameItem>>? BeforeMovement = null,
    Func<bool>? RequestsDraw = null,
    Func<JsonNode?>? Save = null);
