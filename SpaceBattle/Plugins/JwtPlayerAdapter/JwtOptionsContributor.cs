namespace SpaceBattle.Lib;

// The old factory and issuer still accept the three scalar values.
public sealed class JwtOptionsContributor : IServerOptionsContributor
{
    public void Configure(ServerOptions profile, IServerModuleSettings settings)
    {
        if (settings.Read<JwtOptions>("Jwt") is not { } jwt) return;
        profile.JwtIssuer = jwt.Issuer ?? profile.JwtIssuer;
        profile.JwtAudience = jwt.Audience ?? profile.JwtAudience;
        profile.JwtSecret = jwt.Secret ?? profile.JwtSecret;
    }
}
