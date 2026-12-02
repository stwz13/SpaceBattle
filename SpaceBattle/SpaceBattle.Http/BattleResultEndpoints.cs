using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal static class BattleResultEndpoints
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/games/{id}/result", async (HttpContext context, string id, IServerApplication server) =>
        {
            var player = await PlayerRequestAuthentication.Authenticate(context, server.Tokens);
            if (player is null) return Results.Unauthorized();
            if (player.GameId != id) return Results.StatusCode(StatusCodes.Status403Forbidden);
            if (context.RequestServices.GetService<IHttpBattleResultReader>() is { } legacy)
                return await legacy.Read(server.Runtime, id);
            if (context.RequestServices.GetService<IHttpBattleResultQuery>() is { } extension)
                return await extension.Read(server.Runtime, id);
            if (server.Runtime.Games.FirstOrDefault(game => game.Id == id) is not { } host)
                return Results.NotFound();
            BattleProgress? result = null;
            await host.Execute(() => result = BattleSimulationModule.ReadProgress());
            return result is null ? Results.NotFound() : Results.Ok(result);
        });
    }
}
