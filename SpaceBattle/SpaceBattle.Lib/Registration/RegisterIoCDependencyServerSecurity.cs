namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyServerSecurity(ServerOptions options) : ICommand
{
    public IPlayerTokenValidator? Validator { get; init; }

    public void Execute()
    {
        var validator = Validator ?? throw new InvalidOperationException("The selected server profile has no player token validator.");
        new RegisterIoCDependencyPlayerAuthentication(validator).Execute();
        new RegisterIoCDependencyCommandWhitelist(options.AllowedCommands).Execute();
        new RegisterIoCDependencyAccessRules().Execute();
    }
}
