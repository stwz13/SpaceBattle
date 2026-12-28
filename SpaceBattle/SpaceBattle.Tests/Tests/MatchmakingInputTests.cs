using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Moq;
using SpaceBattle.Http;
using SpaceBattle.Lib;
using SpaceBattle.Plugins.PlayerMatchmaking;

namespace SpaceBattle.Tests;

public sealed class MatchmakingInputTests
{
    [Theory]
    [InlineData("ab", 15)]
    [InlineData("abcdefghijklmnopqrstuvwxyz1234567", 15)]
    [InlineData("pilót", 15)]
    [InlineData("pilot\n", 15)]
    [InlineData("pilot", 14)]
    [InlineData("pilot", 129)]
    public void Credentials_Reject_Values_Outside_The_Account_Contract(string login, int passwordLength)
    {
        Assert.Null(PlayerCredentials.Parse(login, new string('A', passwordLength)));
    }

    [Theory]
    [InlineData("A_-", 15)]
    [InlineData("ABCDEFGHIJKLMNOPQRSTUVWXYZ123456", 128)]
    public void Credentials_Accept_Boundaries_And_Canonicalize_Only_The_Login(string login, int passwordLength)
    {
        var password = new string('A', passwordLength);
        var credentials = Assert.IsType<PlayerCredentials>(PlayerCredentials.Parse(login, password));
        Assert.Equal(login.ToLowerInvariant(), credentials.Login);
        Assert.Equal(password, credentials.Password);
    }

    [Fact]
    public void Unknown_Account_Cannot_Authenticate_Even_If_The_Dummy_Hash_Verifies()
    {
        var hasher = new SuccessfulDummyHasher();
        var accounts = new PlayerAccounts(new UnknownPlayers(), hasher);
        var credentials = PlayerCredentials.Parse("pilot", "example passphrase")!;

        Assert.Null(accounts.Verify(credentials));
        Assert.Equal(("dummy", credentials.Password), hasher.Verified);
    }

    [Fact]
    public void Account_Tokens_Reject_Expired_And_Oversized_Payloads()
    {
        var protector = new EphemeralDataProtectionProvider().CreateProtector("test").ToTimeLimitedDataProtector();
        var sessions = new AccountSessions(protector);
        Assert.Null(sessions.Verify(protector.Protect("pilot", DateTimeOffset.UtcNow.AddMinutes(-1))));
        Assert.Null(sessions.Verify(new string('A', 1025)));
        Assert.Equal("pilot", sessions.Verify(sessions.Issue("pilot").AccessToken));
    }

    [Fact]
    public async Task Store_Reports_A_Corrupt_Account_And_Keeps_A_Previous_Registration()
    {
        var directory = Directory.CreateTempSubdirectory("SpaceBattle-Accounts-");
        try
        {
            var store = new DirectoryPlayerStore(directory.FullName);
            var player = new RegisteredPlayer("player-id", "hash");
            Assert.True(store.TryAdd("pilot", player));
            Assert.False(store.TryAdd("pilot", new RegisteredPlayer("different-id", "different-hash")));
            var accountFile = Assert.Single(directory.GetFiles());
            if (!OperatingSystem.IsWindows())
                Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(accountFile.FullName));
            Assert.Equal(player, store.Find("pilot"));

            await File.WriteAllTextAsync(accountFile.FullName, "null");
            Assert.Throws<InvalidDataException>(() => store.Find("pilot"));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void Matchmaking_Components_Reject_Missing_Collaborators_At_Construction()
    {
        var rooms = Mock.Of<IGameRuleRooms>();
        var pairing = new FirstWaitingOpponent();
        var lobbies = new MatchLobbyFactory(rooms, (_, _, _) => { });
        var queue = new MatchmakingQueue(pairing, lobbies, TimeProvider.System);
        var sessions = new AccountSessions(
            new EphemeralDataProtectionProvider().CreateProtector("test").ToTimeLimitedDataProtector());
        var tokens = Mock.Of<IPlayerTokenIssuer>();
        var store = new UnknownPlayers();
        var passwords = new SuccessfulDummyHasher();
        var accounts = new PlayerAccounts(store, passwords);
        using var limits = new CredentialRateLimit();

        Assert.Throws<ArgumentNullException>("protector", () => new AccountSessions(null!));
        Assert.Throws<ArgumentNullException>("rooms", () => new MatchLobbyFactory(null!, (_, _, _) => { }));
        Assert.Throws<ArgumentNullException>("grant", () => new MatchLobbyFactory(rooms, null!));
        Assert.Throws<ArgumentNullException>("pairing", () => new MatchmakingQueue(null!, lobbies, TimeProvider.System));
        Assert.Throws<ArgumentNullException>("lobbies", () => new MatchmakingQueue(pairing, null!, TimeProvider.System));
        Assert.Throws<ArgumentNullException>("clock", () => new MatchmakingQueue(pairing, lobbies, null!));
        Assert.Throws<ArgumentNullException>("queue", () => new MatchmakingRoutes(null!, sessions, tokens));
        Assert.Throws<ArgumentNullException>("sessions", () => new MatchmakingRoutes(queue, null!, tokens));
        Assert.Throws<ArgumentNullException>("tokens", () => new MatchmakingRoutes(queue, sessions, null!));
        Assert.Throws<ArgumentNullException>("accounts", () => new PlayerAccountRoutes(null!, sessions, limits));
        Assert.Throws<ArgumentNullException>("sessions", () => new PlayerAccountRoutes(accounts, null!, limits));
        Assert.Throws<ArgumentNullException>("limits", () => new PlayerAccountRoutes(accounts, sessions, null!));
        Assert.Throws<ArgumentNullException>("store", () => new PlayerAccounts(null!, passwords));
        Assert.Throws<ArgumentNullException>("passwords", () => new PlayerAccounts(store, null!));
    }

    private sealed class UnknownPlayers : IRegisteredPlayerStore
    {
        public RegisteredPlayer? Find(string normalizedLogin) => null;
        public bool TryAdd(string normalizedLogin, RegisteredPlayer player) =>
            throw new InvalidOperationException("This test store only supports lookup.");
    }

    private sealed class SuccessfulDummyHasher : IPasswordHasher<RegisteredPlayer>
    {
        public (string Hash, string Password)? Verified { get; private set; }

        public string HashPassword(RegisteredPlayer user, string password) => "dummy";

        public PasswordVerificationResult VerifyHashedPassword(RegisteredPlayer user, string hashedPassword, string providedPassword)
        {
            Verified = (hashedPassword, providedPassword);
            return PasswordVerificationResult.Success;
        }
    }
}
