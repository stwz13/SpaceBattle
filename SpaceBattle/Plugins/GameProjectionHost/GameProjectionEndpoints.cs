using System.Text.Json.Nodes;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class GameProjectionEndpoints : IHttpRouteModule
{
    public void Map(WebApplication app)
    {
        app.MapGet("/games/{id}/state", (HttpContext context, string id, IServerApplication server) =>
            Read(context, id, server, GameProjections.State));
        app.MapGet("/games/{id}/result", (HttpContext context, string id, IServerApplication server) =>
            Read(context, id, server, GameProjections.Result));
    }

    private static async Task<IResult> Read(HttpContext context, string id, IServerApplication server,
        GamePluginService<Func<PlayerIdentity, JsonObject?>> projection)
    {
        var player = await PlayerRequestAuthentication.Authenticate(context, server.Tokens);
        if (player is null) return Results.Unauthorized();
        if (player.GameId != id) return Results.StatusCode(StatusCodes.Status403Forbidden);
        return await GameRequestDispatch.Run(context, async () =>
        {
            var cancellation = context.RequestAborted;
            var host = server.Runtime.Games.FirstOrDefault(game => game.Id == id);
            JsonObject? document = null;
            var registered = false;
            if (host is { State: GameHostState.Running })
                await host.Execute(() =>
                {
                    if (host.State == GameHostState.Running)
                        registered = ScopedGameProjection.TryRead(projection, player, out document);
                }).WaitAsync(cancellation);
            if (registered) return document is null ? Results.NotFound() : Results.Ok(document);
            var fallback = context.RequestServices.GetService<IHttpGameProjectionFallback>();
            if (fallback is not null && await fallback.Read(projection, player, cancellation) is { } result)
                return result;
            if (host is not null && host.State != GameHostState.Running)
                throw new ServerOverloadedException("The game is temporarily unavailable.");
            return Results.NotFound();
        });
    }
}
