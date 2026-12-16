using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;

namespace SpaceBattle.Http;

internal sealed class OperatorTransferAccess(IConfiguration configuration) : IOperatorTransferAccess
{
    private readonly IConfiguration _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));

    public IResult? Denial(HttpContext context)
    {
        var token = _configuration["ServerTransfer:OperatorToken"];
        if (string.IsNullOrWhiteSpace(token) || token.Length < 32) return Results.NotFound();

        var address = context.Connection.RemoteIpAddress;
        if (!context.Request.IsHttps && (address is null ||
            !IPAddress.IsLoopback(address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address)))
            return Results.StatusCode(StatusCodes.Status403Forbidden);

        if (!AuthenticationHeaderValue.TryParse(context.Request.Headers.Authorization, out var authorization)
            || !string.Equals(authorization.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase)
            || authorization.Parameter is not { } supplied
            || !CryptographicOperations.FixedTimeEquals(Digest(supplied), Digest(token)))
            return Results.Unauthorized();
        return null;
    }

    private static byte[] Digest(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));
}
