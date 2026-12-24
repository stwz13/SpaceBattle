using System.Net;
using System.Text.Json;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class PeerTransferEndpoints : IHttpRouteModule
{
    public void Map(WebApplication app)
    {
        var routes = app.MapGroup(PeerTransferRoutes.Root);
        routes.AddEndpointFilter(Dispatch);
        routes.MapPut("/{id:guid}", async (Guid id, HttpContext context, IIncomingTransfers transfers) =>
        {
            var preparation = await Read<PeerPreparation>(context);
            await transfers.Prepare(id, preparation);
            return Results.Created(PeerTransferRoutes.Session(id), (object?)null);
        });
        routes.MapPut("/{id:guid}" + PeerTransferRoutes.Commit, async (Guid id, HttpContext context, IIncomingTransfers transfers) =>
            Outcome(transfers.Commit(id, await Read<PeerMessage[]>(context))));
        routes.MapPut("/{id:guid}" + PeerTransferRoutes.Abort, (Guid id, IIncomingTransfers transfers) => Outcome(transfers.Abort(id)));
        routes.MapDelete("/{id:guid}", (Guid id, IIncomingTransfers transfers) =>
        {
            transfers.Forget(id);
            return Results.NoContent();
        });
        routes.MapPost(PeerTransferRoutes.Messages, async (HttpContext context, IIncomingTransfers transfers) =>
        {
            transfers.Send(await Read<PeerMessage>(context));
            return Results.NoContent();
        });
    }

    private static async ValueTask<object?> Dispatch(EndpointFilterInvocationContext invocation, EndpointFilterDelegate next)
    {
        var context = invocation.HttpContext;
        var key = context.RequestServices.GetRequiredService<IPeerTransferKey>();
        var policy = context.RequestServices.GetRequiredService<ITransferTransportPolicy>();
        if (!policy.AllowsIncoming(context.Request.IsHttps, context.Connection.RemoteIpAddress)
            || !key.Accepts(context.Request.Headers.Authorization.ToString())) return Results.Unauthorized();
        try { return await next(invocation); }
        catch (ServerOverloadedException) { return Results.StatusCode(StatusCodes.Status503ServiceUnavailable); }
        catch (TransferConflictException) { return Results.Conflict(); }
        catch (KeyNotFoundException) { return Results.NotFound(); }
        catch (UnauthorizedAccessException) { return Results.StatusCode(StatusCodes.Status403Forbidden); }
        catch (IOException) { return Results.StatusCode(StatusCodes.Status502BadGateway); }
        catch (Exception error) when (error is FormatException or JsonException or ArgumentException)
        {
            return Results.BadRequest();
        }
    }

    private static async Task<T> Read<T>(HttpContext context) where T : class =>
        await context.Request.ReadFromJsonAsync<T>(context.RequestAborted)
        ?? throw new MessageFormatException("The request body is required.");

    private static IResult Outcome(bool committed) => committed
        ? Results.NoContent() : Results.StatusCode(StatusCodes.Status410Gone);
}
