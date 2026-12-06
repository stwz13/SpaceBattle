using System.Text.Json.Nodes;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class BattleArchiveProjection(IBattleResultReader? archive) : IHttpGameProjectionFallback
{
    public Task<IResult?> Read(GamePluginService<Func<PlayerIdentity, JsonObject?>> projection,
        PlayerIdentity player, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (projection != GameProjections.State && projection != GameProjections.Result)
            return Task.FromResult<IResult?>(null);

        IResult? result = archive?.Find(player.GameId) is { } saved
            ? Results.Ok(projection == GameProjections.State ? new BattleObservation(saved, [], Archived: true) : (object)saved)
            : null;
        return Task.FromResult(result);
    }
}
