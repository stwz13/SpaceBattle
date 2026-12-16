using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;

namespace SpaceBattle.Http;

internal static class PluginOperatorAccess
{
    public static IResult? Denial(HttpContext context, IConfiguration configuration)
    {
        var token = configuration["Server:GamePlugins:AdminToken"];
        if (string.IsNullOrWhiteSpace(token)) return Results.NotFound();
        if (!AuthenticationHeaderValue.TryParse(context.Request.Headers.Authorization, out var authorization)
            || !string.Equals(authorization.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase)
            || authorization.Parameter is not { } supplied
            || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(supplied), Encoding.UTF8.GetBytes(token)))
            return Results.Unauthorized();
        return null;
    }
}
