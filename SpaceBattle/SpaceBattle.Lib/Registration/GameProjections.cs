using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

public static class GameProjections
{
    public static GamePluginService<Func<PlayerIdentity, JsonObject?>> State { get; } = new("GameProjections.State");
    public static GamePluginService<Func<PlayerIdentity, JsonObject?>> Result { get; } = new("GameProjections.Result");
    public static GamePluginService<Func<PlayerIdentity, JsonObject?>> ProgramTurn { get; } = new("GameProjections.ProgramTurn");
}
