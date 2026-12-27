using System.Text.Json;

namespace SpaceBattle.Lib;

public interface IProgramShipField
{
    string Name { get; }
    JsonElement Read(IGameItem ship);
}
