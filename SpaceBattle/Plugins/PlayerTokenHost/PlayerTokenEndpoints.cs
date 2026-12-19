using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class PlayerTokenEndpoints : IHttpRouteModule
{
    private static readonly IReadOnlyDictionary<Type, Func<PlayerTokenResult, HttpContext, IResult>> Responses =
        new Dictionary<Type, Func<PlayerTokenResult, HttpContext, IResult>>
        {
            [typeof(PlayerTokenResult.Issued)] = static (result, context) => Ok(((PlayerTokenResult.Issued)result).Token, context),
            [typeof(PlayerTokenResult.InvalidCredentials)] = static (_, _) => Results.Unauthorized(),
            [typeof(PlayerTokenResult.GameForbidden)] = static (_, _) => Results.StatusCode(StatusCodes.Status403Forbidden)
        };

    public void Map(WebApplication app) => app.MapPost("/auth/player-token", Issue);

    private static async Task<IResult> Issue(PlayerTokenRequest request, PlayerTokenService tokens, HttpContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Login) || string.IsNullOrWhiteSpace(request.Password) ||
            string.IsNullOrWhiteSpace(request.Game))
            return Results.BadRequest(new { error = "Login, password and game are required." });

        var result = await tokens.Issue(request.Login, request.Password, request.Game, context.RequestAborted);
        return Responses[result.GetType()](result, context);
    }

    private static IResult Ok(IssuedPlayerToken token, HttpContext context)
    {
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(new { accessToken = token.AccessToken, tokenType = "Bearer", expiresIn = token.ExpiresIn });
    }

    private sealed record PlayerTokenRequest(string? Login, string? Password, string? Game);
}
