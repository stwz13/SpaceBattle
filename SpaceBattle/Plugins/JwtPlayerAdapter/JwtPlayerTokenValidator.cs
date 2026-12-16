using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace SpaceBattle.Lib;

public sealed class JwtPlayerTokenValidator(JsonWebTokenHandler handler, TokenValidationParameters parameters,
    Func<System.Security.Claims.ClaimsIdentity, PlayerIdentity> identity) : IPlayerTokenValidator
{
    public async Task<PlayerIdentity> Validate(string token)
    {
        if (string.IsNullOrWhiteSpace(token)) throw new UnauthorizedAccessException("A bearer token is required.");
        var result = await handler.ValidateTokenAsync(token, parameters).ConfigureAwait(false);
        if (!result.IsValid) throw new UnauthorizedAccessException("Invalid bearer token.");
        return identity(result.ClaimsIdentity);
    }
}
