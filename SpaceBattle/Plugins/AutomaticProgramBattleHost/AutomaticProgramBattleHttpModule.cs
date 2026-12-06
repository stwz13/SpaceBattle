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
        app.UseMiddleware<AutomaticProgramBattleHttpAccess>();
    }
}
