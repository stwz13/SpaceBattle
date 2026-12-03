using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class PlayerPluginEndpoints : IHttpRouteModule
{
    public void Map(WebApplication app) => app.MapGet("/games/{id}/plugins", List);

    private static async Task<IResult> List(string id, HttpContext context, IServerApplication server,
        ServerOptions options, IReadOnlyDictionary<string, ICommandPlugin> plugins)
    {
        var player = await PlayerRequestAuthentication.Authenticate(context, server.Tokens);
        if (player is null) return Results.Unauthorized();
        if (player.GameId != id) return Results.StatusCode(StatusCodes.Status403Forbidden);

        context.Response.Headers.CacheControl = "no-store";
        if (!options.Players.TryGetValue(player.PlayerId, out var access))
            return Results.Ok(new { commands = Array.Empty<PluginCommand>() });

        var commands = plugins.Keys.Intersect(options.AllowedCommands, StringComparer.Ordinal)
            .Intersect(access.Commands, StringComparer.Ordinal).Order(StringComparer.Ordinal)
            .Select(name => new PluginCommand(name, options.CommandTargets[name])).ToArray();
        return Results.Ok(new { commands });
    }

    private sealed record PluginCommand(string Name, string TargetArgument);
}
