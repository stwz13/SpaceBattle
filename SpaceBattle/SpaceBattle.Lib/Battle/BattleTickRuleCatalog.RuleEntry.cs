using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

internal sealed partial class BattleTickRuleCatalog
{
    internal sealed record RuleEntry(IBattleTickRule Rule, Func<JsonNode?> Save);
}
