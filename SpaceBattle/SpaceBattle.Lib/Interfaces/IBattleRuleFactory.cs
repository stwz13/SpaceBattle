using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

/// <summary>Creates independent hooks for each battle on its game scope.</summary>
public interface IBattleRuleFactory
{
    string Name { get; }
    BattleRuleHooks Create(BattleRuleContext context, JsonNode? restored);
}
