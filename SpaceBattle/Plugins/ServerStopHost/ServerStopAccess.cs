using System.Net;

namespace SpaceBattle.Http;

internal sealed class ServerStopAccess(IConfiguration configuration)
{
    private readonly IConfiguration _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));

    public IResult? Denial(HttpContext context)
    {
        var token = _configuration["Server:Shutdown:OperatorToken"];
        if (string.IsNullOrWhiteSpace(token) || token.Length < 32) return Results.NotFound();

        var address = context.Connection.RemoteIpAddress;
        if (!context.Request.IsHttps && (address is null ||
            !IPAddress.IsLoopback(address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address)))
            return Results.StatusCode(StatusCodes.Status403Forbidden);

        return OperatorTokenAuthentication.Matches(context, token) ? null : Results.Unauthorized();
    }
}
