using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

public interface IGameObjectIds
{
    string Next();
    JsonNode Save();
    void Restore(JsonNode node);
}
