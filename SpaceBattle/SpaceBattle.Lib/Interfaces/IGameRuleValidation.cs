using System.Text.Json;

namespace SpaceBattle.Lib;

public interface IGameRuleValidation
{
    void Validate(IReadOnlyDictionary<string, JsonElement> parameters);
    void ValidateRoster(IReadOnlyDictionary<string, JsonElement> parameters, IReadOnlyList<string> participants);
}
