using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;

namespace SpaceBattle.Http;

public static class OperatorTokenAuthentication
{
    public static bool Matches(HttpContext context, string expected) =>
        AuthenticationHeaderValue.TryParse(context.Request.Headers.Authorization, out var authorization)
        && string.Equals(authorization.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase)
        && authorization.Parameter is { } supplied
        && CryptographicOperations.FixedTimeEquals(Digest(supplied), Digest(expected));

    private static byte[] Digest(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));
}
