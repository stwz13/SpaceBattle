using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class PlayerTransferEndpoints : IHttpRouteModule
{
    public void Map(WebApplication app)
    {
        app.MapPost("/games/{id}/transfer", async (string id, HttpContext context, [FromServices] HttpGameServices services) =>
        {
            var player = await PlayerRequestAuthentication.Authenticate(context, services.Tokens);
            if (player is null) return Results.Unauthorized();
            if (player.GameId != id || !player.CanTransfer) return Results.StatusCode(StatusCodes.Status403Forbidden);
            return await GameRequestDispatch.Run(context, async () =>
            {
                using var body = await JsonDocument.ParseAsync(context.Request.Body, cancellationToken: context.RequestAborted);
                if (body.RootElement.ValueKind != JsonValueKind.Object
                    || !body.RootElement.TryGetProperty("destination", out var destination)
                    || destination.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(destination.GetString()))
                    throw new MessageFormatException("A destination name is required.");
                await services.Transfer(id, destination.GetString()!);
                return Results.NoContent();
            });
        });
    }
}
