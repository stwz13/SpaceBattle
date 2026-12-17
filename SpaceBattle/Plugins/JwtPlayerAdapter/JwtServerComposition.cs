namespace SpaceBattle.Lib;

/// <summary>Explicit JWT profile for direct callers of the legacy server and registration APIs.</summary>
public static class JwtServerComposition
{
    public static ServerApplication Create(ServerOptions options, ISnapshotStore? snapshots = null,
        Action? configureCommands = null, ILog? log = null, IEnumerable<IServerExtension>? modules = null,
        IGameInputFacade? input = null, IGameSnapshotFormatWriter? snapshotWriter = null) =>
        ServerComposition.Create(options, snapshots, configureCommands, log, modules ?? [],
            input ?? GameInputFacade.Default, snapshotWriter, settings => CreateValidator(new JwtValidatorFactory(), settings));

    public static IPlayerTokenValidator CreateValidator(IPlayerTokenValidatorFactory factory, ServerOptions options)
    {
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(options);
        var jwt = JwtOptions.Read(options);
        return factory.Create(jwt.Issuer, jwt.Audience, jwt.Secret);
    }

    public static void RegisterFactory() =>
        IoCRegistrar.Register(AuthenticationDependencies.ValidatorFactory, _ => new JwtValidatorFactory());
}
