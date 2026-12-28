namespace SpaceBattle.Lib;

/// <summary>JWT validation for the configured server profile.</summary>
public static class JwtServerComposition
{
    public static IPlayerTokenValidator CreateValidator(IPlayerTokenValidatorFactory factory, BattleOptions options)
    {
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(options);
        var jwt = JwtOptions.Read(options);
        return factory.Create(jwt.Issuer, jwt.Audience, jwt.Secret);
    }

    public static void RegisterFactory() =>
        IoCRegistrar.Register(AuthenticationDependencies.ValidatorFactory, _ => new JwtValidatorFactory());
}
