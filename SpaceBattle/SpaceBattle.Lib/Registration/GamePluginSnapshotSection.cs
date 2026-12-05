using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

internal sealed record GamePluginSnapshotSection(
    Func<IGamePluginServices, JsonNode?> Save,
    Action<IGamePluginServices, JsonNode> Restore);
