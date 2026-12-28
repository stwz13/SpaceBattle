using Microsoft.AspNetCore.Identity;

namespace SpaceBattle.Plugins.PlayerMatchmaking;

internal sealed class PlayerAccounts
{
    private readonly IRegisteredPlayerStore _store;
    private readonly IPasswordHasher<RegisteredPlayer> _passwords;
    private readonly RegisteredPlayer _unknown;

    public PlayerAccounts(IRegisteredPlayerStore store, IPasswordHasher<RegisteredPlayer> passwords)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _passwords = passwords ?? throw new ArgumentNullException(nameof(passwords));
        var unknown = new RegisteredPlayer("", "");
        _unknown = unknown with { PasswordHash = _passwords.HashPassword(unknown, Guid.NewGuid().ToString("N")) };
    }

    public string? Register(PlayerCredentials credentials)
    {
        var player = new RegisteredPlayer($"player-{Guid.NewGuid():N}", "");
        player = player with { PasswordHash = _passwords.HashPassword(player, credentials.Password) };
        return _store.TryAdd(credentials.Login, player) ? player.PlayerId : null;
    }

    public string? Verify(PlayerCredentials credentials)
    {
        var player = _store.Find(credentials.Login);
        var account = player ?? _unknown;
        var verified = _passwords.VerifyHashedPassword(account, account.PasswordHash, credentials.Password);
        return verified == PasswordVerificationResult.Failed ? null : player?.PlayerId;
    }
}
