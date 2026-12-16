using Microsoft.AspNetCore.Mvc;

namespace SpaceBattle.Http;

internal sealed class GamePluginEndpoints : IHttpRouteModule
{
    public void Map(WebApplication app) => app.MapPut("/games/{id}/plugins/{package}", Activate);

    private static async Task<IResult> Activate(string id, string package, HttpContext context,
        [FromServices] GamePluginActivation activation, [FromServices] IConfiguration configuration)
    {
        if (PluginOperatorAccess.Denial(context, configuration) is { } denial) return denial;

        return await GameRequestDispatch.Run(context, async () =>
        {
            try { await activation.Activate(id, package); }
            catch (InvalidOperationException error) { return Results.Conflict(error.Message); }
            return Results.NoContent();
        });
    }
}
