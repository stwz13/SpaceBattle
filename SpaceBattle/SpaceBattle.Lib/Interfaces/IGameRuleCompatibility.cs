using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

/// <summary>Installs a legacy rules profile and translates its snapshot data.</summary>
public interface IGameRuleCompatibility
{
    IReadOnlyCollection<string> Actions { get; }
    Action<JsonObject>? Install(IReadOnlyList<string> participants, JsonObject? saved);
}
