using System.Text.Json;
using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

internal sealed class ProgramTurnReader(Func<string, IGameHost> find, Func<PlayerIdentity, JsonObject?> project)
    : IProgramTurnReader
{
    public async Task<ProgramTurn> ReadTurn(PlayerIdentity player, CancellationToken cancellationToken)
    {
        if (find(player.GameId) is not IManagedGameHost host)
            throw new KeyNotFoundException("The game is unavailable.");
        if (host.State != GameHostState.Running)
            throw new InvalidOperationException("The game is not running.");

        JsonObject? turn = null;
        await host.Execute(() => turn = project(player)).WaitAsync(cancellationToken);
        if (turn is null) throw new UnauthorizedAccessException("The player has no program turn in this game.");
        return new ProgramTurn(player.GameId, player.PlayerId)
        {
            Data = turn.Where(field => !Reserved(field.Key))
                .ToDictionary(field => field.Key, field => JsonSerializer.SerializeToElement(field.Value), StringComparer.Ordinal)
        };
    }

    private static bool Reserved(string key) =>
        key.Equals("gameId", StringComparison.OrdinalIgnoreCase) || key.Equals("playerId", StringComparison.OrdinalIgnoreCase);
}
