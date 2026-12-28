namespace SpaceBattle.Plugins.PlayerMatchmaking;

internal sealed record RegisteredPlayer(string PlayerId, string PasswordHash);

internal interface IRegisteredPlayerStore
{
    RegisteredPlayer? Find(string normalizedLogin);

    // Atomically reserves the normalized login. An existing account is left intact.
    bool TryAdd(string normalizedLogin, RegisteredPlayer player);
}
