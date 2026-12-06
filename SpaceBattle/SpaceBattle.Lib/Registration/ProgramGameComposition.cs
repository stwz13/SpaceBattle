namespace SpaceBattle.Lib;

public static class ProgramGameComposition
{
    public static IProgramTurnReader Reader(Func<string, IGameHost> find) =>
        new ProgramTurnReader(find, player =>
            ScopedGameProjection.TryRead(GameProjections.ProgramTurn, player, out var document) ? document : null);
}
