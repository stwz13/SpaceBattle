using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal static class PlayerRequestAuthentication
{
    public static async Task<PlayerIdentity?> Authenticate(HttpContext context, IPlayerTokenValidator tokens)
    {
        const string prefix = "Bearer ";
        var header = context.Request.Headers.Authorization.ToString();
        if (!header.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return null;
        try { return await tokens.Validate(header[prefix.Length..]); }
        catch (UnauthorizedAccessException) { return null; }
    }
}
