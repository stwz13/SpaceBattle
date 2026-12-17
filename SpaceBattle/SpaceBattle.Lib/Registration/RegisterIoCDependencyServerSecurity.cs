namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyServerSecurity(ServerOptions options) : ICommand
{
    internal IPlayerTokenValidator? Validator { get; init; }

    public void Execute()
    {
        if (Validator is not null) new RegisterIoCDependencyPlayerAuthentication(Validator).Execute();
        else new RegisterIoCDependencyJwtAuthentication(options.JwtIssuer, options.JwtAudience, options.JwtSecret).Execute();
        new RegisterIoCDependencyCommandWhitelist(options.Authorization.AllowedCommands).Execute();
        new RegisterIoCDependencyAccessRules().Execute();
    }
}
