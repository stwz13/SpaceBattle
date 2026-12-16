using System.Text.Json.Nodes;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public interface IHttpGameProjectionFallback
{
    Task<IResult?> Read(GamePluginService<Func<PlayerIdentity, JsonObject?>> projection,
        PlayerIdentity player, CancellationToken cancellationToken);
}
