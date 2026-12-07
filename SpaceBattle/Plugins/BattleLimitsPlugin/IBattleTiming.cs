using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

internal interface IBattleTiming
{
    bool RequestsDraw();
    JsonNode? Save();
    void Restore(JsonNode data);
    void ExpireProjectiles(IReadOnlyCollection<IGameItem> items);
}
