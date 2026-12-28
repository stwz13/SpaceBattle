using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace SpaceBattle.Plugins.PlayerMatchmaking;

internal interface IAccountSessions
{
    AccountSession Issue(string playerId);
    string? Verify(string bearer);
}

internal sealed record AccountSession(string PlayerId, string AccessToken, string TokenType, int ExpiresIn);

internal sealed class AccountSessions(ITimeLimitedDataProtector protector) : IAccountSessions
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);
    private readonly ITimeLimitedDataProtector _protector = protector ?? throw new ArgumentNullException(nameof(protector));

    public AccountSession Issue(string playerId) =>
        new(playerId, _protector.Protect(playerId, Lifetime), "Bearer", (int)Lifetime.TotalSeconds);

    public string? Verify(string bearer)
    {
        if (bearer.Length > 1024) return null;
        try { return _protector.Unprotect(bearer); }
        catch (CryptographicException) { return null; }
        catch (FormatException) { return null; }
    }
}
