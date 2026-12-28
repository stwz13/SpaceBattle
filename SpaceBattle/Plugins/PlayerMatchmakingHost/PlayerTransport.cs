using System.Net;
using Microsoft.AspNetCore.Routing;

namespace SpaceBattle.Plugins.PlayerMatchmaking;

internal static class PlayerTransport
{
    public static void Secure(RouteGroupBuilder routes) => routes.AddEndpointFilter(async (invocation, next) =>
    {
        var context = invocation.HttpContext;
        context.Response.Headers.CacheControl = "no-store";
        if (!context.Request.IsHttps && !IsLoopback(context.Connection.RemoteIpAddress))
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        return await next(invocation);
    });

    private static bool IsLoopback(IPAddress? address) =>
        address is not null && IPAddress.IsLoopback(address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address);
}
