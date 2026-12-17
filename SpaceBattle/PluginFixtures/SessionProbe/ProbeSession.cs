using SpaceBattle.Lib;

namespace SpaceBattle.PluginFixtures;

internal sealed class ProbeSession(string expected, string game) : IServerExtension, IPlayerTokenValidator
{
    public void Configure(ServerExtensionRegistration registration) => registration.UseTokenValidator(this);

    public Task<PlayerIdentity> Validate(string token) => token == expected
        ? Task.FromResult(new PlayerIdentity("p1", game, false))
        : throw new UnauthorizedAccessException();
}
