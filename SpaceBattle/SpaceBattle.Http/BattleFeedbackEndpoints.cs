using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class BattleFeedbackEndpoints : IHttpRouteModule
{
    public void Map(WebApplication app)
    {
        app.MapGet("/games/{id}/orders/{orderId:guid}", async (HttpContext context, string id, Guid orderId,
            IServerApplication server, OrderFeedbackAccess feedback) =>
        {
            var player = await PlayerRequestAuthentication.Authenticate(context, server.Tokens);
            if (player is null) return Results.Unauthorized();
            if (player.GameId != id) return Results.StatusCode(StatusCodes.Status403Forbidden);
            return feedback.Book?.Find(player, orderId) is { } receipt
                ? Results.Ok(receipt) : Results.NotFound();
        });
        app.MapGet("/games/{id}/state", async (HttpContext context, string id, IServerApplication server,
            IBattleObservationReader observation) =>
        {
            var player = await PlayerRequestAuthentication.Authenticate(context, server.Tokens);
            if (player is null) return Results.Unauthorized();
            if (player.GameId != id) return Results.StatusCode(StatusCodes.Status403Forbidden);
            return await GameRequestDispatch.Run(context, async () =>
                await observation.Read(id, context.RequestAborted) is { } snapshot ? Results.Ok(snapshot) : Results.NotFound());
        });
    }

    public static IResult Accepted(string gameId, Guid? orderId) => orderId is { } id
        ? Results.Accepted($"/games/{Uri.EscapeDataString(gameId)}/orders/{id:D}", new { orderId = id })
        : Results.Accepted();
}
