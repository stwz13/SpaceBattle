using System.Buffers;

namespace SpaceBattle.Plugins.PlayerMatchmaking;

internal sealed class PlayerCredentials
{
    private static readonly SearchValues<char> LoginCharacters =
        SearchValues.Create("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789_-");

    private PlayerCredentials(string login, string password)
    {
        Login = login;
        Password = password;
    }

    public string Login { get; }
    public string Password { get; }

    public static PlayerCredentials? Parse(string? login, string? password) =>
        login is { Length: >= 3 and <= 32 } && !login.AsSpan().ContainsAnyExcept(LoginCharacters)
            && password is { Length: >= 15 and <= 128 }
            ? new PlayerCredentials(login.ToLowerInvariant(), password)
            : null;
}
