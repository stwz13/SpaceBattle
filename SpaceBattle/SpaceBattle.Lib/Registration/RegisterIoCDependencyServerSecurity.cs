namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyServerSecurity(AuthorizationOptions authorization) : ICommand
{
    public RegisterIoCDependencyServerSecurity(ServerOptions options)
        : this(options.Authorization) { }

    public IPlayerTokenValidator? Validator { get; init; }

    public void Execute()
    {
        var validator = Validator ?? throw new InvalidOperationException("The selected server profile has no player token validator.");
        new RegisterIoCDependencyPlayerAuthentication(validator).Execute();
        new RegisterIoCDependencyCommandWhitelist(authorization.AllowedCommands).Execute();
        new RegisterIoCDependencyAccessRules().Execute();
    }
}
