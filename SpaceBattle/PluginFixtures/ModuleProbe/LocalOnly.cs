using SpaceBattle.Lib;

internal sealed class LocalOnly : IBattleExtension, IPlayerTokenValidator
{
    public void Configure(BattleExtensionRegistration registration) => registration.UseTokenValidator(this);
    public Task<PlayerIdentity> Validate(string token) => Task.FromException<PlayerIdentity>(new UnauthorizedAccessException());
}
