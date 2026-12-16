using Microsoft.AspNetCore.Mvc;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public static class ApiEndpoints
{
    public static void Map(WebApplication app)
    {
        app.MapPost("/messages", async (HttpContext context, [FromServices] HttpGameServices services) =>
        {
            var player = await PlayerRequestAuthentication.Authenticate(context, services.Tokens);
            if (player is null) return Results.Unauthorized();
            return await GameRequestDispatch.Run(context, async () =>
            {
                using var reader = new StreamReader(context.Request.Body);
                var payload = await reader.ReadToEndAsync(context.RequestAborted);
                var format = GameInputHttp.Format(context.Request.ContentType);
                if (format is not null && !string.Equals(format, "json", StringComparison.OrdinalIgnoreCase))
                    payload = GameInputCompatibility.WriteJson(context.RequestServices.GetRequiredService<IGameInputFacade>()
                        .ReadDocument(payload, format));
                foreach (var admission in context.RequestServices.GetServices<IHttpMessageAdmission>())
                    if (admission.Receive(player, payload) is { } result) return result;
                if (context.RequestServices.GetService<IHttpMessageSubmission>() is { } extension)
                    return extension.Receive(services.Receiver(player), player, payload);
                services.Receiver(player).Receive(payload);
                return Results.Accepted();
            });
        });
    }
}
