using System.Text.Json.Nodes;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

internal sealed class TestBattleRuleFactory(string name, Func<JsonNode?, BattleRuleHooks> create) : IBattleRuleFactory
{
    public string Name { get; } = name;

    public BattleRuleHooks Create(BattleRuleContext context, JsonNode? restored) => create(restored);
}
