using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

internal sealed class AutomaticProgramBattleHttpAccess(RequestDelegate next)
{
    private readonly RequestDelegate _next = next ?? throw new ArgumentNullException(nameof(next));

    public async Task InvokeAsync(HttpContext context, IConfiguration configuration, AutomaticProgramBattlePresence presence)
    {
        var programOnly = configuration.GetValue<bool>("PlayerPrograms:Automatic:Only");
        if ((!programOnly && !presence.HasActivated) || !IsManualOrder(context.Request, out var message))
        {
            await _next(context);
            return;
        }

        var tokens = context.RequestServices.GetRequiredService<HttpGameServices>().Tokens;
        var player = await PlayerRequestAuthentication.Authenticate(context, tokens);
        if (player is null || (!programOnly && !RequiresProgram(
            context.RequestServices.GetRequiredService<IServerApplication>().Runtime, player, message)))
        {
            await _next(context);
            return;
        }

        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await context.Response.WriteAsJsonAsync(new { error = "Приказы в этой партии выдаются программами игроков." });
    }

    private static bool IsManualOrder(HttpRequest request, out bool message)
    {
        message = false;
        if (!HttpMethods.IsPost(request.Method)) return false;
        var path = request.Path.ToString().TrimEnd('/');
        message = string.Equals(path, "/messages", StringComparison.OrdinalIgnoreCase);
        return message ||
            (path.StartsWith("/games/", StringComparison.OrdinalIgnoreCase) &&
                path.EndsWith("/program/run", StringComparison.OrdinalIgnoreCase));
    }

    private static bool RequiresProgram(IGameRegistry games, PlayerIdentity player, bool message)
    {
        IGameHost host;
        try { host = games.Find(player.GameId); }
        catch (KeyNotFoundException) { return false; }
        if (host is not IManagedGameHost managed) return false;
        using var scope = managed.Game.Scope.Enter();
        var rules = RegisterIoCDependencyGamePlugins.ReadConfiguration().Rules;
        if (!AutomaticProgramBattleRule.IsEnabled(rules)) return false;
        return !message
            || !ProgramSourcesRule.Humans(rules).Contains(player.PlayerId, StringComparer.Ordinal);
    }
}
