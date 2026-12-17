using SpaceBattle.Lib;

internal sealed class LocalOnly : IServerExtension, IPlayerTokenValidator
{
    public void Configure(ServerExtensionRegistration registration) => registration.UseTokenValidator(this);
    public Task<PlayerIdentity> Validate(string token) => Task.FromException<PlayerIdentity>(new UnauthorizedAccessException());
}
