namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyJwtAuthentication(string issuer, string audience, string secret) : ICommand
{
    public void Execute()
    {
        var type = Type.GetType("SpaceBattle.Lib.JwtValidatorFactory, JwtPlayerAdapter", throwOnError: true)!;
        var factory = (IPlayerTokenValidatorFactory)Activator.CreateInstance(type)!;
        new RegisterIoCDependencyPlayerAuthentication(factory.Create(issuer, audience, secret)).Execute();
    }
}
