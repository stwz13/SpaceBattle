using System.Text.Json;

namespace SpaceBattle.Lib;

public interface IGameObjectRuleSchema
{
    bool Supports(string name);
    void Validate(string name, JsonElement value);
    void Install(string name, JsonElement value);
}
