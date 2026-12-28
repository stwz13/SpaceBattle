using System.Net.Http.Headers;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins.PlayerMatchmaking;

internal sealed class MatchmakingRoutes(MatchmakingQueue queue, IAccountSessions sessions, IPlayerTokenIssuer tokens)
    : IHttpRouteModule
{
    private readonly MatchmakingQueue _queue = queue ?? throw new ArgumentNullException(nameof(queue));
    private readonly IAccountSessions _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
    private readonly IPlayerTokenIssuer _tokens = tokens ?? throw new ArgumentNullException(nameof(tokens));

    public void Map(WebApplication app)
    {
        var routes = app.MapGroup("/matchmaking/queue");
        PlayerTransport.Secure(routes);
        routes.MapPost("", (HttpContext context) => WithPlayer(context, Join));
        routes.MapGet("", (HttpContext context) => WithPlayer(context, player => Result(player, _queue.Status(player))));
        routes.MapDelete("", (HttpContext context) => WithPlayer(context, Leave));
    }

    private IResult WithPlayer(HttpContext context, Func<string, IResult> handle)
    {
        if (!AuthenticationHeaderValue.TryParse(context.Request.Headers.Authorization, out var header) ||
            !header.Scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase) || header.Parameter is not { } bearer)
            return Results.Unauthorized();

        return _sessions.Verify(bearer) is { } player ? handle(player) : Results.Unauthorized();
    }

    private IResult Join(string player)
    {
        MatchmakingStatus status;
        try { status = _queue.Join(player); }
        catch (ServerOverloadedException) { return Results.StatusCode(StatusCodes.Status503ServiceUnavailable); }
        catch (InvalidOperationException) { return Results.Conflict(); }
        return Result(player, status);
    }

    private IResult Leave(string player)
    {
        _queue.Leave(player);
        return Results.NoContent();
    }

    private IResult Result(string player, MatchmakingStatus status)
    {
        if (status.Match is not { } match)
            return Results.Ok(new { status = status.IsWaiting ? "waiting" : "idle" });

        var token = _tokens.Issue(player, match.GameId);
        return Results.Ok(new
        {
            status = "matched",
            match.GameId,
            match.OpponentId,
            token.AccessToken,
            token.ExpiresIn,
            tokenType = "Bearer"
        });
    }
}
