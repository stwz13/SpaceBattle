using System.Text.Json;

namespace SpaceBattle.Lib;

public interface IGameParameterReader<out T>
{
    string Name { get; }
    T ReadValue(JsonElement value);
}
