using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using App;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SpaceBattle.Http;
using SpaceBattle.Lib;
using SpaceBattle.Plugins.PlayerMatchmaking;

namespace SpaceBattle.Tests;

public sealed class MatchmakingHttpTests : IDisposable
{
    private const string Queue = "/matchmaking/queue";
    private const string Register = "/auth/register";
    private const string Login = "/auth/login";
    private const string Password = "an example player passphrase";
    private readonly DirectoryInfo _accounts = Directory.CreateTempSubdirectory("SpaceBattle-Accounts-");

    [Fact]
    public async Task Players_Use_Their_Own_Game_Tokens_To_Start_The_Matched_Lobby()
    {
        await using var host = new Factory(_accounts.FullName);
        using var first = Client(host);
        using var second = Client(host);
        using var stranger = Client(host);
        using var anonymous = await stranger.PostAsync(Queue, null);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        var firstId = await RegisterAndLogin(first, "one");
        var secondId = await RegisterAndLogin(second, "two");
        await RegisterAndLogin(stranger, "stranger");

        Assert.Equal("idle", (await Status(stranger)).Status);
        Assert.Equal("waiting", (await Join(first)).Status);
        Assert.Equal("waiting", (await Join(first)).Status);
        var pairing = await Join(second);
        var match = await Status(first);
        Assert.Equal("matched", match.Status);
        Assert.Equal(match.GameId, pairing.GameId);
        Assert.Equal(secondId, match.OpponentId);
        Assert.Equal(firstId, pairing.OpponentId);
        Assert.Equal("idle", (await Status(stranger)).Status);
        var rules = $"/games/{match.GameId}/rules";

        using var accountSessionCannotReadLobby = await first.GetAsync(rules);
        Assert.Equal(HttpStatusCode.Unauthorized, accountSessionCannotReadLobby.StatusCode);
        GameBearer(first, match);
        GameBearer(second, pairing);
        var server = host.Services.GetRequiredService<IBattleApplication>();
        Assert.Equal(new PlayerIdentity(firstId, match.GameId!, false), await server.Tokens.Validate(match.AccessToken!));
        Assert.Equal(new PlayerIdentity(secondId, match.GameId!, false), await server.Tokens.Validate(pairing.AccessToken!));
        using var gameTokenCannotEnterQueue = await first.PostAsync(Queue, null);
        Assert.Equal(HttpStatusCode.Unauthorized, gameTokenCannotEnterQueue.StatusCode);
        using var otherGame = await first.GetAsync("/games/other/rules");
        Assert.Equal(HttpStatusCode.Forbidden, otherGame.StatusCode);
        stranger.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            host.Services.GetRequiredService<IPlayerTokenIssuer>().Issue("outsider", match.GameId!).AccessToken);
        using var excluded = await stranger.GetAsync(rules);
        Assert.Equal(HttpStatusCode.Forbidden, excluded.StatusCode);

        var fleets = new Dictionary<string, string[]> { [firstId] = ["fighter"], [secondId] = ["fighter"] };
        var parameters = new Dictionary<string, object> { ["Fleet.Starting"] = new { fleets } };
        using var proposal = await first.PutAsJsonAsync(rules, CurrentBattleTestConfiguration.Rules(new { parameters }));
        Assert.Equal(HttpStatusCode.OK, proposal.StatusCode);
        using var firstConfirmation = await first.PostAsync(rules + "/1/confirm", null);
        using var earlyStart = await first.PostAsync(rules + "/1/start", null);
        using var secondConfirmation = await second.PostAsync(rules + "/1/confirm", null);
        using var start = await first.PostAsync(rules + "/1/start", null);
        Assert.Equal(HttpStatusCode.NoContent, firstConfirmation.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, earlyStart.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, secondConfirmation.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, start.StatusCode);
        var game = Assert.IsAssignableFrom<IManagedGameHost>(server.Runtime.Find(match.GameId!));
        string? ownedShip = null;
        string? opposingShip = null;
        object? ownedDirection = null;
        object? opposingDirection = null;
        await game.Enqueue(() =>
        {
            var items = Ioc.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage);
            ownedShip = (string)Assert.Single(items.GetSnapshot(), item => Equals(item.GetProperty("Owner"), firstId)).GetProperty("Id");
            opposingShip = (string)Assert.Single(items.GetSnapshot(), item => Equals(item.GetProperty("Owner"), secondId)).GetProperty("Id");
            ownedDirection = items.Get(ownedShip).GetProperty("Direction");
            opposingDirection = items.Get(opposingShip).GetProperty("Direction");
        }).WaitAsync(TimeSpan.FromSeconds(10));

        using var allowedOrder = await Order(first, match.GameId!, ownedShip!);
        using var rejectedOrder = await Order(first, match.GameId!, opposingShip!);
        Assert.Equal(HttpStatusCode.Accepted, allowedOrder.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, rejectedOrder.StatusCode);
        await game.Enqueue(() =>
        {
            var items = Ioc.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage);
            Assert.NotEqual(ownedDirection, items.Get(ownedShip!).GetProperty("Direction"));
            Assert.Equal(opposingDirection, items.Get(opposingShip!).GetProperty("Direction"));
        }).WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task Registration_Is_Unique_And_Login_Survives_A_Host_Restart()
    {
        string playerId;
        AuthenticationHeaderValue? session;
        await using (var host = new Factory(_accounts.FullName))
        {
            using var client = Client(host);
            playerId = await RegisterAndLogin(client, "Pilot");
            session = client.DefaultRequestHeaders.Authorization;
            using var duplicate = await client.PostAsJsonAsync(Register, new { login = "PILOT", password = Password + " other" });
            Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
            var file = Assert.Single(_accounts.GetFiles());
            Assert.DoesNotContain(Password, await File.ReadAllTextAsync(file.FullName));
        }

        await using var restarted = new Factory(_accounts.FullName);
        using var next = Client(restarted);
        next.DefaultRequestHeaders.Authorization = session;
        using var oldSession = await next.GetAsync(Queue);
        Assert.Equal(HttpStatusCode.Unauthorized, oldSession.StatusCode);
        using var wrong = await next.PostAsJsonAsync(Login, new { login = "pilot", password = Password + " wrong" });
        using var missing = await next.PostAsJsonAsync(Login, new { login = "unknown", password = Password });
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, missing.StatusCode);
        Assert.Equal(playerId, await SignIn(next, "pilot"));
    }

    [Fact]
    public async Task Concurrent_Joins_Produce_One_Lobby_And_Cancellation_Only_Removes_The_Callers_Ticket()
    {
        await using var host = new Factory(_accounts.FullName);
        using var cancelled = Client(host);
        using var first = Client(host);
        using var second = Client(host);
        await RegisterAndLogin(cancelled, "cancelled");
        var firstId = await RegisterAndLogin(first, "one");
        var secondId = await RegisterAndLogin(second, "two");

        Assert.Equal("waiting", (await Join(cancelled)).Status);
        using var cancel = await cancelled.DeleteAsync(Queue);
        Assert.Equal(HttpStatusCode.NoContent, cancel.StatusCode);
        var responses = await Task.WhenAll(Join(first), Join(first), Join(second), Join(second));
        var current = await Status(first);
        Assert.Equal(secondId, current.OpponentId);
        Assert.Equal(firstId, (await Status(second)).OpponentId);
        Assert.Equal(current.GameId, Assert.Single(responses.Where(result => result.Status == "matched")
            .Select(result => result.GameId).Distinct()));
        using var clear = await first.DeleteAsync(Queue);
        Assert.Equal(HttpStatusCode.NoContent, clear.StatusCode);
        Assert.Equal("idle", (await Status(first)).Status);
        Assert.Equal("idle", (await Status(cancelled)).Status);
        Assert.Equal(current.GameId, (await Status(second)).GameId);
        Assert.NotNull(host.Services.GetRequiredService<IGameRuleRooms>().Find(current.GameId!));
    }

    [Theory]
    [InlineData(false, HttpStatusCode.Conflict)]
    [InlineData(true, HttpStatusCode.ServiceUnavailable)]
    public async Task Failed_Lobby_Creation_Keeps_The_Waiting_Player_Available_For_Retry(bool overloaded, HttpStatusCode expected)
    {
        await using var standard = new Factory(_accounts.FullName);
        await using var host = standard.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.AddShared<IMatchLobbyFactory>(provider =>
                new FailOnce(new MatchLobbyFactory(provider.GetRequiredService<IGameRuleRooms>(),
                    provider.GetRequiredService<MatchFleetGrant>().Add), overloaded))));
        using var first = Client(host);
        using var second = Client(host);
        await RegisterAndLogin(first, "one");
        await RegisterAndLogin(second, "two");
        await Join(first);
        using var failure = await second.PostAsync(Queue, null);
        Assert.Equal(expected, failure.StatusCode);
        Assert.Equal("waiting", (await Status(first)).Status);
        Assert.Equal("idle", (await Status(second)).Status);
        var match = await Join(second);
        Assert.Equal("matched", match.Status);
        Assert.NotNull(match.GameId);
        Assert.Equal(match.GameId, (await Status(first)).GameId);
    }

    [Fact]
    public async Task Protected_Routes_Reject_Plain_Remote_Requests_And_Invalid_Input()
    {
        await using var original = new Factory(_accounts.FullName);
        await using var host = original.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddSingleton<IStartupFilter>(
                new RemoteAddress(IPAddress.Parse("192.0.2.1")))));
        using var insecure = host.CreateClient();
        using var forbidden = await insecure.PostAsJsonAsync(Register, new { login = "valid", password = Password });
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        using var client = Client(host);
        using var missing = await client.PostAsJsonAsync(Register, new { login = "valid" });
        using var invalid = await client.PostAsJsonAsync(Register, new { login = "../bad", password = Password });
        using var malformed = await client.PostAsync(Register, new StringContent("{", null, "application/json"));
        using var absent = await client.PostAsync(Register, new StringContent("null", null, "application/json"));
        using var large = await client.PostAsJsonAsync(Register, new { login = "valid", password = new string('a', 5000) });
        using var wrongType = await client.PostAsync(Register, new StringContent("{}"));
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, absent.StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, large.StatusCode);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, wrongType.StatusCode);
        Assert.Empty(_accounts.GetFiles());
    }

    [Fact]
    public async Task Disabled_Matchmaking_Exposes_No_Account_Or_Queue_Routes()
    {
        await using var host = new Factory(_accounts.FullName, enabled: false);
        using var client = Client(host);
        using var registration = await client.PostAsJsonAsync(Register, new { login = "pilot", password = Password });
        using var queue = await client.GetAsync(Queue);
        Assert.Equal(HttpStatusCode.NotFound, registration.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, queue.StatusCode);
    }

    [Fact]
    public async Task Registration_And_Login_Share_The_Hosts_Credential_Rate_Limit()
    {
        await using var host = new Factory(_accounts.FullName);
        using var client = Client(host);
        var limits = host.Services.GetRequiredService<CredentialRateLimit>();
        foreach (var _ in Enumerable.Range(0, 20))
        {
            using var permit = limits.AcquireAttempt(null);
            Assert.True(permit.IsAcquired);
        }
        using var registration = await client.PostAsJsonAsync(Register, new { login = "pilot", password = Password });
        using var login = await client.PostAsJsonAsync(Login, new { login = "pilot", password = Password });
        Assert.Equal(HttpStatusCode.TooManyRequests, registration.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, login.StatusCode);
    }

    [Fact]
    public async Task Authentication_Requests_Are_Rejected_While_All_Hash_Workers_Are_Busy()
    {
        await using var host = new Factory(_accounts.FullName);
        using var client = Client(host);
        var limits = host.Services.GetRequiredService<CredentialRateLimit>();
        using var first = limits.AcquireWorker();
        using var second = limits.AcquireWorker();
        using var third = limits.AcquireWorker();
        using var fourth = limits.AcquireWorker();
        Assert.True(first.IsAcquired && second.IsAcquired && third.IsAcquired && fourth.IsAcquired);

        using var response = await client.PostAsJsonAsync(Login, new { login = "pilot", password = Password });
        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Forbidden)]
    [InlineData("127.0.0.1", HttpStatusCode.Unauthorized)]
    [InlineData("::ffff:127.0.0.1", HttpStatusCode.Unauthorized)]
    public async Task Plain_Http_Requires_A_Loopback_Peer(string? address, HttpStatusCode expected)
    {
        await using var original = new Factory(_accounts.FullName);
        var peer = address is null ? null : IPAddress.Parse(address);
        await using var host = original.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddSingleton<IStartupFilter>(new RemoteAddress(peer))));
        using var client = host.CreateClient();
        using var response = await client.GetAsync(Queue);
        Assert.Equal(expected, response.StatusCode);
    }

    private static HttpClient Client(WebApplicationFactory<HttpFixture> host) =>
        host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    private static async Task<string> RegisterAndLogin(HttpClient client, string login)
    {
        using var response = await client.PostAsJsonAsync(Register, new { login, password = Password });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = Assert.IsType<CreatedPlayer>(await response.Content.ReadFromJsonAsync<CreatedPlayer>());
        Assert.Equal(created.PlayerId, await SignIn(client, login));
        return created.PlayerId;
    }

    private static async Task<string> SignIn(HttpClient client, string login)
    {
        using var response = await client.PostAsJsonAsync(Login, new { login, password = Password });
        response.EnsureSuccessStatusCode();
        Assert.True(response.Headers.CacheControl?.NoStore);
        var session = Assert.IsType<AccountSession>(await response.Content.ReadFromJsonAsync<AccountSession>());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(session.TokenType, session.AccessToken);
        return session.PlayerId;
    }

    private static async Task<QueueResponse> Join(HttpClient client)
    {
        using var response = await client.PostAsync(Queue, null);
        return await ReadQueue(response);
    }

    private static async Task<QueueResponse> Status(HttpClient client)
    {
        using var response = await client.GetAsync(Queue);
        return await ReadQueue(response);
    }

    private static async Task<QueueResponse> ReadQueue(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        Assert.True(response.Headers.CacheControl?.NoStore);
        return Assert.IsType<QueueResponse>(await response.Content.ReadFromJsonAsync<QueueResponse>());
    }

    private static void GameBearer(HttpClient client, QueueResponse match) =>
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", match.AccessToken);

    private static Task<HttpResponseMessage> Order(HttpClient client, string gameId, string target) =>
        client.PostAsJsonAsync("/messages", new { gameId, command = "FleetOrder", args = new { id = target, action = "Rotation" } });

    public void Dispose() => _accounts.Delete(recursive: true);

    private sealed record CreatedPlayer(string PlayerId);
    private sealed record QueueResponse(string Status, string? GameId, string? OpponentId, string? AccessToken);

    private sealed class FailOnce(IMatchLobbyFactory inner, bool overloaded) : IMatchLobbyFactory
    {
        private bool _failed;

        public string Create(string first, string second)
        {
            if (_failed) return inner.Create(first, second);
            _failed = true;
            throw overloaded ? new ServerOverloadedException("Test overload.") : new InvalidOperationException("Test conflict.");
        }
    }

    private sealed class RemoteAddress(IPAddress? address) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (context, run) =>
            {
                context.Connection.RemoteIpAddress = address;
                await run(context);
            });
            next(app);
        };
    }

    private sealed class Factory(string path, bool enabled = true) : WebApplicationFactory<HttpFixture>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder.UseSetting("Server:Profile", "full")
                .UseSetting("PlayerMatchmaking:Enabled", enabled.ToString())
                .UseSetting("PlayerMatchmaking:AccountsPath", path)
                .ConfigureLogging(logging => logging.ClearProviders())
                .WithLongRunningBattle().ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Server:Jwt:Secret"] = AuthenticationTests.Secret,
                    ["Server:Snapshots:RestoreOnStart"] = "false",
                    ["Server:Snapshots:SnapshotOnStop"] = "false"
                }));
    }
}
