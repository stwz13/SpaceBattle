using System.Text.Json;

namespace SpaceBattle.Lib;

public interface IGameRuleInstallation
{
    void Install(IReadOnlyDictionary<string, JsonElement> parameters);
    void Initialize(IReadOnlyDictionary<string, JsonElement> parameters, IReadOnlyList<string> participants);
}
