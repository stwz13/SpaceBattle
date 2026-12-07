using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

internal sealed class AutomaticProgramBattleHttpModule : IHttpRouteModule
{
    public void Map(WebApplication app)
    {
        app.MapGet("/players/me/program", async (HttpContext context, IServerApplication server, IPlayerProgramStore store) =>
        {
            var player = await PlayerRequestAuthentication.Authenticate(context, server.Tokens);
            if (player is null) return Results.Unauthorized();
            return Results.Ok(new { language = store.Find(player.PlayerId)?.Language });
        });
        app.MapGet("/games/{id}/round", async (string id, HttpContext context, IServerApplication server) =>
        {
            var player = await PlayerRequestAuthentication.Authenticate(context, server.Tokens);
            if (player is null) return Results.Unauthorized();
            if (player.GameId != id) return Results.StatusCode(StatusCodes.Status403Forbidden);
            var host = RoundHttpAdmission.FindGame(server.Runtime, id);
            if (host is null || RoundHttpAdmission.FindOrders(host) is not { } inbox) return Results.NotFound();
            if (!inbox.IsHuman(player.PlayerId)) return Results.StatusCode(StatusCodes.Status403Forbidden);
            context.Response.Headers.CacheControl = "no-store";
            return Results.Ok(new { round = host.State == GameHostState.Running ? inbox.GetOpenRound(player.PlayerId) : null });
        });
        app.UseMiddleware<AutomaticProgramBattleHttpAccess>();
    }
}
