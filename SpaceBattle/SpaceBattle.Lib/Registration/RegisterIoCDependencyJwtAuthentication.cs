namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyJwtAuthentication(string issuer, string audience, string secret) : ICommand
{
    public void Execute()
    {
        var factory = App.Ioc.Resolve<IPlayerTokenValidatorFactory>(AuthenticationDependencies.ValidatorFactory);
        new RegisterIoCDependencyPlayerAuthentication(factory.Create(issuer, audience, secret)).Execute();
    }
}
