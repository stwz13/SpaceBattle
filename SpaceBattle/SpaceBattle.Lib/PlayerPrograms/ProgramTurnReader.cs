namespace SpaceBattle.Lib;

internal sealed class ProgramTurnReader(Func<string, IGameHost> find, Func<PlayerIdentity, ProgramShip[]> project)
    : IProgramTurnReader
{
    public async Task<ProgramTurn> ReadTurn(PlayerIdentity player, CancellationToken cancellationToken)
    {
        if (find(player.GameId) is not IManagedGameHost host)
            throw new KeyNotFoundException("The game is unavailable.");
        if (host.State != GameHostState.Running)
            throw new InvalidOperationException("The game is not running.");

        ProgramShip[] ships = [];
        await host.Execute(() => ships = project(player)).WaitAsync(cancellationToken);
        if (ships.Length == 0) throw new UnauthorizedAccessException("The player has no active ships in this game.");
        return new ProgramTurn(player.GameId, player.PlayerId, ships);
    }
}
