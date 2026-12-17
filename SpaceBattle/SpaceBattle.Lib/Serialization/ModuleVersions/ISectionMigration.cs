using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

public interface ISectionMigration
{
    int From { get; }
    JsonNode Upgrade(JsonNode source);
}
