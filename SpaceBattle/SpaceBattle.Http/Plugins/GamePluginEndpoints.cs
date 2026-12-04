using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;

namespace SpaceBattle.Http;

internal sealed class GamePluginEndpoints : IHttpRouteModule
{
    public void Map(WebApplication app) => app.MapPut("/games/{id}/plugins/{package}", Activate);

    private static async Task<IResult> Activate(string id, string package, HttpContext context,
        [FromServices] GamePluginActivation activation, [FromServices] IConfiguration configuration)
    {
        var token = configuration["Server:GamePlugins:AdminToken"];
        if (string.IsNullOrWhiteSpace(token)) return Results.NotFound();
        if (!AuthenticationHeaderValue.TryParse(context.Request.Headers.Authorization, out var authorization)
            || !string.Equals(authorization.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase)
            || authorization.Parameter is not { } supplied
            || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(supplied), Encoding.UTF8.GetBytes(token)))
            return Results.Unauthorized();

        return await GameRequestDispatch.Run(context, async () =>
        {
            try { await activation.Activate(id, package); }
            catch (InvalidOperationException error) { return Results.Conflict(error.Message); }
            return Results.NoContent();
        });
    }
}
