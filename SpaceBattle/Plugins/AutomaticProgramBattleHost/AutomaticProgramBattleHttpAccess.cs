using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

internal sealed class AutomaticProgramBattleHttpAccess(RequestDelegate next)
{
    private readonly RequestDelegate _next = next ?? throw new ArgumentNullException(nameof(next));

    public async Task InvokeAsync(HttpContext context, IConfiguration configuration, AutomaticProgramBattlePresence presence)
    {
        var programOnly = configuration.GetValue<bool>("PlayerPrograms:Automatic:Only");
        if ((programOnly || presence.HasActivated) && IsManualOrder(context.Request))
        {
            var tokens = context.RequestServices.GetRequiredService<HttpGameServices>().Tokens;
            var player = await PlayerRequestAuthentication.Authenticate(context, tokens);
            if (player is not null && (programOnly || RequiresProgram(
                context.RequestServices.GetRequiredService<IServerApplication>().Runtime, player.GameId)))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(new { error = "Приказы в этой партии выдаются программами игроков." });
                return;
            }
        }
        await _next(context);
    }

    private static bool IsManualOrder(HttpRequest request)
    {
        if (!HttpMethods.IsPost(request.Method)) return false;
        var path = request.Path.Value?.TrimEnd('/');
        return string.Equals(path, "/messages", StringComparison.OrdinalIgnoreCase) ||
            (path?.StartsWith("/games/", StringComparison.OrdinalIgnoreCase) == true &&
                path.EndsWith("/program/run", StringComparison.OrdinalIgnoreCase));
    }

    private static bool RequiresProgram(IGameRegistry games, string gameId)
    {
        IGameHost host;
        try { host = games.Find(gameId); }
        catch (KeyNotFoundException) { return false; }
        if (host is not IManagedGameHost managed) return false;
        using var scope = managed.Game.Scope.Enter();
        return AutomaticProgramBattleRule.IsEnabled(RegisterIoCDependencyGamePlugins.ReadConfiguration().Rules);
    }
}
