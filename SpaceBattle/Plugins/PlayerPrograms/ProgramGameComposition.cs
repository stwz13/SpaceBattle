using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

public static class ProgramGameComposition
{
    public static GamePluginService<Func<PlayerIdentity, JsonObject?>> Turn => ProgramTurnProjection.Turn;

    public static IProgramTurnReader Reader(Func<string, IGameHost> find) =>
        new ProgramTurnReader(find, player =>
            ScopedGameProjection.TryRead(Turn, player, out var document) ||
            ScopedGameProjection.TryRead(GameProjections.ProgramTurn, player, out document) ? document : null);
}
