using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

public interface IPluginSnapshotRegistration
{
    void RegisterSnapshotSection(string name, Func<IGamePluginServices, JsonNode?> save,
        Action<IGamePluginServices, JsonNode> restore);
}
