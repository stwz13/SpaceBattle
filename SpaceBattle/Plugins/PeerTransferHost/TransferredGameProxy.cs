using System.Net.Http.Headers;

namespace SpaceBattle.Http;

internal sealed class TransferredGameProxy(IGameLocation locations, IHttpClientFactory clients) : IHttpRouteModule
{
    private const string Hops = "X-Game-Transfer-Hops";

    public void Map(WebApplication app) => app.Use(async (context, next) =>
    {
        var request = context.Request;
        var parts = request.Path.Value?.Split('/');
        if (!HttpMethods.IsGet(request.Method) ||
            parts is not (["", "games", _, "state" or "result" or "round" or "replay"] or
                          ["", "games", _, "orders", _]))
        {
            await next(context);
            return;
        }

        try
        {
            var origin = await locations.Locate(parts[2], context.RequestAborted);
            if (origin != null)
            {
                await Forward(context, origin);
                return;
            }
        }
        catch (Exception error) when (error is HttpRequestException or TimeoutException or OperationCanceledException
            && !context.RequestAborted.IsCancellationRequested)
        {
            if (context.Response.HasStarted) throw;
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return;
        }
        await next(context);
    });

    private async Task Forward(HttpContext context, Uri origin)
    {
        var request = context.Request;
        var count = 0;
        if (request.Headers.TryGetValue(Hops, out var hops) &&
            (!int.TryParse(hops, out count) || count is < 0 or >= 8))
        {
            context.Response.StatusCode = StatusCodes.Status508LoopDetected;
            return;
        }
        using var message = new HttpRequestMessage(HttpMethod.Get,
            new Uri(origin, request.Path.ToUriComponent() + request.QueryString.ToUriComponent()));
        if (AuthenticationHeaderValue.TryParse(request.Headers.Authorization, out var auth) &&
            auth.Scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase))
            message.Headers.Authorization = auth;
        message.Headers.Add(Hops, (count + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
        using var client = clients.CreateClient(PeerTransferConnection.ClientName);
        using var remote = await client.SendAsync(message, context.RequestAborted);
        context.Response.StatusCode = (int)remote.StatusCode;
        context.Response.Headers.CacheControl = "no-store";
        context.Response.ContentType = remote.Content.Headers.ContentType?.ToString();
        await remote.Content.CopyToAsync(context.Response.Body, context.RequestAborted);
    }
}
