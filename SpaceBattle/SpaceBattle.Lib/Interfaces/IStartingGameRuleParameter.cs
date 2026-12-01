using System.Text.Json;

namespace SpaceBattle.Lib;

public interface IRosterGameRuleParameter : IGameRuleParameter
{
    void ValidateRoster(JsonElement value, IReadOnlyList<string> participants);
}

public interface IStartingGameRuleParameter : IGameRuleParameter
{
    void Initialize(JsonElement value, IReadOnlyList<string> participants);
}
