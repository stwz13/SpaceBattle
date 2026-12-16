using System.Text.Json;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class OperatorTransferEndpoints(IOperatorTransferAccess access) : IHttpRouteModule
{
    private const int MaxBodyBytes = 4096;
    private readonly IOperatorTransferAccess _access = access ?? throw new ArgumentNullException(nameof(access));

    public void Map(WebApplication app)
    {
        var routes = app.MapGroup("/operations/transfers");
        routes.AddEndpointFilter(Authorize);
        routes.MapGet("", (IServerApplication server, ITransferTargetCatalog catalog) =>
        {
            var targets = catalog.List();
            return Results.Ok(new
            {
                games = server.Runtime.Games.Where(game => game.State == GameHostState.Running)
                    .Select(game => game.Id).Order(StringComparer.Ordinal).ToArray(),
                destinations = targets.Select(target => target.Name).ToArray(),
                targets
            });
        });
        routes.MapPost("", Transfer);
    }

    private ValueTask<object?> Authorize(EndpointFilterInvocationContext request, EndpointFilterDelegate next)
    {
        request.HttpContext.Response.Headers.CacheControl = "no-store";
        return _access.Denial(request.HttpContext) is { } denial
            ? ValueTask.FromResult<object?>(denial) : next(request);
    }

    private static Task<IResult> Transfer(HttpContext context, IServerApplication server,
        IReadOnlyDictionary<string, IRemoteServer> peers, HttpGameServices services) =>
        GameRequestDispatch.Run(context, async () =>
        {
            if (!context.Request.HasJsonContentType())
                return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
            if (context.Request.ContentLength is > MaxBodyBytes)
                return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);

            var body = new byte[MaxBodyBytes + 1];
            var size = await context.Request.Body.ReadAtLeastAsync(body, body.Length, false, context.RequestAborted);
            if (size > MaxBodyBytes) return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
            var request = JsonSerializer.Deserialize<OperatorTransferRequest>(body.AsSpan(0, size), JsonSerializerOptions.Web);
            if (request is null || string.IsNullOrWhiteSpace(request.GameId) || string.IsNullOrWhiteSpace(request.Destination))
                throw new MessageFormatException("A game identifier and destination name are required.");
            if (!peers.ContainsKey(request.Destination))
                return Results.NotFound(new { error = "Unknown transfer destination." });
            var host = server.Runtime.Games.FirstOrDefault(game => game.Id == request.GameId);
            if (host is null) return Results.NotFound(new { error = "Game not found on the source server." });
            if (host.State != GameHostState.Running)
                return Results.Conflict(new { error = "The game is not available for transfer." });

            try { await services.Transfer(request.GameId, request.Destination); }
            catch (IOException) when (host.State == GameHostState.Moved) { return Results.NoContent(); }
            catch (InvalidOperationException) when (host.State != GameHostState.Running)
            {
                return Results.Conflict(new { error = "The game state changed before the transfer could start." });
            }
            return Results.NoContent();
        });
}
