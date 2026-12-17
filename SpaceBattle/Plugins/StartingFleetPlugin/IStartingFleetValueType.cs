using System.Text.Json;

namespace SpaceBattle.Lib;

public interface IStartingFleetValueType
{
    string Tag { get; }
    object Read(JsonElement value, JsonElement constraint);
}
