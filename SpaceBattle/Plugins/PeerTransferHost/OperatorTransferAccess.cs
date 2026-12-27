using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;

namespace SpaceBattle.Http;

internal sealed class OperatorTransferAccess(IConfiguration configuration, ITransferTransportPolicy transport) : IOperatorTransferAccess
{
    public OperatorTransferAccess(IConfiguration configuration) : this(configuration, new SecureTransferTransport()) { }

    private readonly IConfiguration _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));

    public IResult? Denial(HttpContext context)
    {
        var token = _configuration["ServerTransfer:OperatorToken"];
        if (string.IsNullOrWhiteSpace(token) || token.Length < 32) return Results.NotFound();

        if (!transport.AllowsIncoming(context.Request.IsHttps, context.Connection.RemoteIpAddress))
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
