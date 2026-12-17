using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

// A projection provider needs only the key and the runtime DTOs, not the execution package.
internal static class ProgramTurnProjection
{
    internal static GamePluginService<Func<PlayerIdentity, JsonObject?>> Turn { get; } =
        GamePluginService<Func<PlayerIdentity, JsonObject?>>.DeclareTransient("Plugins.PlayerPrograms.Turn");
}
