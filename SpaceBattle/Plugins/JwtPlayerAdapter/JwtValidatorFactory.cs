using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace SpaceBattle.Lib;

public sealed class JwtValidatorFactory : IPlayerTokenValidatorFactory
{
    public IPlayerTokenValidator Create(string issuer, string audience, string secret)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(issuer);
        ArgumentException.ThrowIfNullOrWhiteSpace(audience);
        ArgumentException.ThrowIfNullOrWhiteSpace(secret);
        var key = Encoding.UTF8.GetBytes(secret);
        if (key.Length < 32) throw new ArgumentException("The signing key must contain at least 32 UTF-8 bytes.");
        var parameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = issuer,
            ValidateAudience = true,
            ValidAudience = audience,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            ClockSkew = TimeSpan.Zero,
            ValidateIssuerSigningKey = true,
            RequireSignedTokens = true,
            IssuerSigningKey = new SymmetricSecurityKey(key),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256]
        };
        return new JwtPlayerTokenValidator(new JsonWebTokenHandler { MapInboundClaims = false }, parameters,
            claims => new PlayerIdentity(Required(claims, "sub"), Required(claims, "game"), claims.HasClaim("permission", "transfer")));
    }

    private static string Required(ClaimsIdentity identity, string type)
    {
        var claims = identity.FindAll(type).ToArray();
        return claims.Length == 1 && !string.IsNullOrWhiteSpace(claims[0].Value) ? claims[0].Value
            : throw new UnauthorizedAccessException($"The token must contain one '{type}' claim.");
    }
}
