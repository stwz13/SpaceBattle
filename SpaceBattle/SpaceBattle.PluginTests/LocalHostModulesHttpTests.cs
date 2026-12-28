using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Dashboard;
using SpaceBattle.Http;
using SpaceBattle.Lib;
using SpaceBattle.Plugins.BattlePlayback;
using SpaceBattle.Plugins.LocalGames;

namespace SpaceBattle.PluginTests;

public sealed class LocalHostModulesHttpTests
{
    private const string Password = "test account password";
    private const string Create = "/local/games/from-login";

    [Theory]
    [InlineData(null, false)]
    [InlineData("192.0.2.1", false)]
    [InlineData("::ffff:192.0.2.1", false)]
    [InlineData("::ffff:127.0.0.1", true)]
    [InlineData("::1", true)]
    public void Local_games_require_a_loopback_peer(string? value, bool allowed) =>
        Assert.Equal(allowed, LocalGameRoutes.IsLocal(value is null ? null : IPAddress.Parse(value)));

    [Fact]
    public async Task Game_grants_preserve_the_first_roster_and_configured_games()
    {
        var access = new LocalGameAccess(new Dictionary<string, string[]> { ["a"] = ["configured"] }, ["a", "b"]);
        access.GrantCreatedGame("new", "a", "b");
        Assert.Throws<InvalidOperationException>(() => access.GrantCreatedGame("new", "c", "d"));
        Assert.True(await access.Allows("a", "configured", default));
        Assert.False(await access.Allows("a", "unknown", default));
        Assert.True(await access.Allows("a", "new", default));
        Assert.True(await access.Allows("b", "new", default));
        Assert.False(await access.Allows("c", "new", default));
    }

    [Fact]
    public async Task Enabled_host_without_local_players_denies_creation_even_after_valid_login()
    {
        var configuration = new ConfigurationManager { ["LocalGames:Enabled"] = "true" };
        var services = new ServiceCollection();
        new LocalGamesHostModule().Configure(services, configuration);
        using var provider = services.BuildServiceProvider();
        Assert.False(provider.GetRequiredService<LocalGameAccess>().CanCreate("p1"));
        await using var host = new Factory(enabled: true, configure: collection =>
            collection.AddShared(new LocalGameAccess(new Dictionary<string, string[]>(), ["p2"])));
        using var client = host.CreateClient();
        using var result = await client.PostAsJsonAsync(Create, new { login = "alice", password = Password, opponent = "p2" });
        Assert.Equal(HttpStatusCode.Forbidden, result.StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Configured_Host_Modules_Expose_Their_Apis_On_The_Standard_Host(bool replayEnabled)
    {
        await using var host = new Factory(enabled: true);
        using var alice = host.CreateClient();
        using var bob = host.CreateClient();

        using var dashboard = await alice.GetAsync("/dashboard/api");
        Assert.Equal(HttpStatusCode.OK, dashboard.StatusCode);

        using var denied = await alice.PostAsJsonAsync(Create, new { login = "alice", password = "invalid", opponent = "p2" });
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        using var invalidOpponent = await alice.PostAsJsonAsync(Create, new { login = "alice", password = Password, opponent = "p3" });
        Assert.Equal(HttpStatusCode.BadRequest, invalidOpponent.StatusCode);
        using var created = await alice.PostAsJsonAsync(Create, new { login = "alice", password = Password, opponent = "p2" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var lobby = await created.Content.ReadFromJsonAsync<JsonElement>();
        var game = lobby.GetProperty("gameId").GetString()!;
        var jwt = lobby.GetProperty("accessToken").GetString()!;
        Assert.Equal(new PlayerIdentity("p1", game, false),
            await host.Services.GetRequiredService<IServerApplication>().Tokens.Validate(jwt));
        alice.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
        using var joined = await bob.PostAsJsonAsync("/auth/player-token", new { login = "bob", password = Password, game });
        Assert.Equal(HttpStatusCode.OK, joined.StatusCode);
        var bobToken = await joined.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(3600, bobToken.GetProperty("expiresIn").GetInt32());

        var catalog = await alice.GetFromJsonAsync<JsonElement>("/rule-library");
        Assert.Contains("battle-replay-v1", catalog.GetProperty("plugins").EnumerateArray().Select(value => value.GetString()));
        using var unauthenticated = await bob.GetAsync($"/games/{game}/replay");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
        using var unrelated = await alice.GetAsync($"/games/{game}-other/replay");
        Assert.Equal(HttpStatusCode.Forbidden, unrelated.StatusCode);
        using var beforeStart = await alice.PostAsync($"/games/{game}/abort", null);
        Assert.Equal(HttpStatusCode.NotFound, beforeStart.StatusCode);

        bob.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bobToken.GetProperty("accessToken").GetString());
        var rules = $"/games/{game}/rules";
        using var proposed = await alice.PutAsJsonAsync(rules, new
        {
            plugins = BattlePackages.Keys.Append(replayEnabled ? "battle-replay-v1" : "battle-events-v1").ToArray(),
            parameters = new Dictionary<string, object>
            {
                ["Fleet.Starting"] = new { fleets = new { p1 = new[] { "fighter" }, p2 = new[] { "fighter" } } }
            }
        });
        Assert.True(proposed.IsSuccessStatusCode, await proposed.Content.ReadAsStringAsync());
        using var first = await alice.PostAsync(rules + "/1/confirm", null);
        using var second = await bob.PostAsync(rules + "/1/confirm", null);
        using var started = await alice.PostAsync(rules + "/1/start", null);
        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, started.StatusCode);

        var replay = $"/games/{game}/replay";
        if (!replayEnabled)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var metrics = host.Services.GetRequiredService<BattleEventMetrics>();
            while (metrics.ObservedTicks == 0) await Task.Delay(10, timeout.Token);
            using var missing = await alice.GetAsync(replay, timeout.Token);
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
            using var stop = await bob.PostAsync($"/games/{game}/abort", null, timeout.Token);
            Assert.Equal(HttpStatusCode.Accepted, stop.StatusCode);
            while (metrics.ObservedFinishes == 0) await Task.Delay(10, timeout.Token);
            Assert.Equal(1, metrics.ObservedFinishes);
            return;
        }
        var opening = await ReadRecording(alice, replay, finished: false);
        Assert.Equal(2, opening.GetProperty("items").GetArrayLength());

        using var stranger = host.CreateClient();
        var issuer = host.Services.GetRequiredService<IPlayerTokenIssuer>();
        stranger.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", issuer.Issue("p3", game).AccessToken);
        using var blockedReplay = await stranger.GetAsync(replay);
        using var blockedAbort = await stranger.PostAsync($"/games/{game}/abort", null);
        Assert.Equal(HttpStatusCode.Forbidden, blockedReplay.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, blockedAbort.StatusCode);

        using var abort = await bob.PostAsync($"/games/{game}/abort", null);
        Assert.Equal(HttpStatusCode.Accepted, abort.StatusCode);
        var closing = await ReadRecording(alice, replay + "?after=1", finished: true);
        Assert.Equal(JsonValueKind.Null, closing.GetProperty("progress").GetProperty("winner").ValueKind);
    }

    [Fact]
    public async Task Standard_Host_Without_Optional_Modules_Leaves_Their_Routes_Unregistered()
    {
        await using var host = new Factory(enabled: false);
        using var client = host.CreateClient();
        foreach (var route in new[] { Create, "/dashboard/api", "/games/demo/replay" })
        {
            using var response = await client.GetAsync(route);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
    }

    [Theory]
    [InlineData("inbox", "steady", "fifo")]
    [InlineData("messages", "ramp", "priority")]
    [InlineData("collisions", "burst", "priority")]
    public async Task Dashboard_Publishes_Metrics_And_Only_Allows_Authenticated_Lab_Requests(
        string workload, string profile, string queue)
    {
        const string accessKey = "dashboard-test-key";
        const string lab = "/dashboard/lab/runs";
        await using var host = new Factory(enabled: true, dashboardAccessKey: accessKey);
        using var client = host.CreateClient();
        using var denied = await client.GetAsync("/dashboard/api");
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes("dashboard:" + accessKey)));
        using var missingHeader = await client.PostAsJsonAsync(lab, new { });
        Assert.Equal(HttpStatusCode.Forbidden, missingHeader.StatusCode);
        client.DefaultRequestHeaders.Add("X-SpaceBattle-Lab", "1");
        using var invalid = await client.PostAsJsonAsync(lab, new { durationSeconds = 1 });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var started = await client.PostAsJsonAsync(lab, new
        {
            workload, profile, queue, durationSeconds = 2, workers = 1, rate = 40, workMicroseconds = 200
        });
        Assert.Equal(HttpStatusCode.Accepted, started.StatusCode);
        var path = Assert.IsType<Uri>(started.Headers.Location).ToString();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        JsonElement run;
        do
        {
            await Task.Delay(TimeSpan.FromMilliseconds(50), timeout.Token);
            var detail = await client.GetFromJsonAsync<JsonElement>(path, timeout.Token);
            run = detail.GetProperty("run");
        }
        while (run.GetProperty("verdict").ValueKind == JsonValueKind.Null);
        Assert.Equal("complete", run.GetProperty("status").GetString());
        Assert.True(run.GetProperty("totals").GetProperty("completed").GetInt32() > 0);
        Assert.True(run.GetProperty("totals").GetProperty("work").GetProperty("p50").GetDouble() >= .2);
        var history = await client.GetFromJsonAsync<JsonElement>(lab, timeout.Token);
        Assert.Single(history.EnumerateArray());
        using var stopCompleted = await client.PostAsync(path + "/stop", null, timeout.Token);
        Assert.Equal(HttpStatusCode.Conflict, stopCompleted.StatusCode);
        var metrics = await client.GetFromJsonAsync<JsonElement>("/dashboard/api?minutes=1", timeout.Token);
        Assert.True(metrics.TryGetProperty("routes", out _));
    }

    [Fact]
    public async Task Remote_peer_is_denied_before_local_game_authentication()
    {
        await using var host = new Factory(enabled: true, useKestrel: false);
        var result = await host.Server.SendAsync(context =>
        {
            context.Request.Method = "GET";
            context.Request.Path = "/local/games";
            context.Connection.RemoteIpAddress = IPAddress.Parse("192.0.2.10");
        });
        Assert.Equal(403, result.Response.StatusCode);
        Assert.Equal("no-store", result.Response.Headers.CacheControl.ToString());
    }

    [Fact]
    public async Task Only_Local_Pilots_With_A_Valid_Token_Can_Create_A_Duel()
    {
        await using var host = new Factory(enabled: true);
        using var client = host.CreateClient();
        const string route = "/local/games";
        foreach (var header in new[] { null, "Basic dGVzdA==", "Bearer", "Bearer invalid" })
        {
            client.DefaultRequestHeaders.Remove("Authorization");
            if (header is not null) client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", header);
            using var denied = await client.GetAsync(route);
            Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
            Assert.True(denied.Headers.CacheControl?.NoStore);
        }
        var issuer = host.Services.GetRequiredService<IPlayerTokenIssuer>();
        client.DefaultRequestHeaders.Authorization = new("Bearer", issuer.Issue("visitor", "demo").AccessToken);
        using var forbidden = await client.PostAsJsonAsync(route, new { opponent = "p2" });
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        client.DefaultRequestHeaders.Authorization = new("Bearer", issuer.Issue("p1", "demo").AccessToken);
        using var available = await client.GetAsync(route);
        Assert.Equal(HttpStatusCode.NoContent, available.StatusCode);
        foreach (var opponent in new[] { null, " ", "p1", "unknown" })
        {
            using var invalid = await client.PostAsJsonAsync(route, new { opponent });
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }
        using var created = await client.PostAsJsonAsync(route, new { opponent = " p2 " });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var lobby = await created.Content.ReadFromJsonAsync<JsonElement>();
        var game = lobby.GetProperty("gameId").GetString()!;
        var access = host.Services.GetRequiredService<IPlayerGameAccess>();
        Assert.True(await access.Allows("p1", game, default));
        Assert.True(await access.Allows("p2", game, default));
        Assert.False(await access.Allows("visitor", game, default));
        Assert.False(await access.Allows("p2", "missing", default));
    }

    [Fact]
    public async Task Login_Requires_Both_Credentials_Before_Creating_A_Local_Game()
    {
        await using var host = new Factory(enabled: true);
        using var client = host.CreateClient();
        using var available = await client.GetAsync(Create);
        Assert.Equal(HttpStatusCode.NoContent, available.StatusCode);
        foreach (var (login, password) in new[] { (" ", Password), ("alice", "") })
        {
            using var invalid = await client.PostAsJsonAsync(Create, new { login, password, opponent = "p2" });
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }
    }

    internal static WebApplicationFactory<HttpFixture> DashboardHost(string? key = null, Action<IServiceCollection>? configure = null, bool useKestrel = true) =>
        new Factory(enabled: true, dashboardAccessKey: key, configure: configure);

    private static readonly Dictionary<string, string> BattlePackages = new()
    {
        ["battle-v1"] = "BattleRulesPlugin",
        ["battle-presentation-v1"] = "BattlePresentationPlugin",
        ["movement-v1"] = "MovementPlugin",
        ["single-step-v1"] = "SingleStepPathsPlugin",
        ["shooting-v1"] = "ShootingPlugin",
        ["damage-v1"] = "DamagePlugin",
        ["collisions-v1"] = "CollisionPlugin",
        ["starting-fleet-v1"] = "StartingFleetPlugin"
    };

    private static async Task<JsonElement> ReadRecording(HttpClient client, string path, bool finished)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (true)
        {
            using var response = await client.GetAsync(path, timeout.Token);
            if (response.IsSuccessStatusCode)
            {
                var data = await response.Content.ReadFromJsonAsync<JsonElement>(timeout.Token);
                foreach (var entry in data.GetProperty("frames").EnumerateArray())
                {
                    var frame = entry.GetProperty("frame");
                    var progress = frame.GetProperty("progress");
                    if (progress.GetProperty("hasStarted").GetBoolean() && progress.GetProperty("isFinished").GetBoolean() == finished)
                        return frame;
                }
            }
            else Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            await Task.Delay(TimeSpan.FromMilliseconds(20), timeout.Token);
        }
    }

    private sealed class Factory : WebApplicationFactory<HttpFixture>
    {
        private readonly bool _enabled;
        private readonly string? _dashboardAccessKey;
        private readonly Action<IServiceCollection>? _configure;

        public Factory(bool enabled, string? dashboardAccessKey = null, Action<IServiceCollection>? configure = null, bool useKestrel = true)
        {
            _enabled = enabled;
            _dashboardAccessKey = dashboardAccessKey;
            _configure = configure;
            if (useKestrel) UseKestrel(0);
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            if (_configure is not null) builder.ConfigureServices(_configure);
            if (_enabled)
            {
                builder.UseSetting("Server:BattleEvents:Metrics", "true");
                builder.UseSetting("LocalGames:Enabled", "true");
                builder.UseSetting("Server:HostPlugins:LocalGames", typeof(LocalGamesHostModule).Assembly.Location);
                builder.UseSetting("Server:HostPlugins:Playback", typeof(BattlePlaybackHostModule).Assembly.Location);
                builder.UseSetting("Server:HostPlugins:Dashboard", typeof(ServerDashboardModule).Assembly.Location);
                if (_dashboardAccessKey is not null) builder.UseSetting("Dashboard:AccessKey", _dashboardAccessKey);
            }
            builder.ConfigureAppConfiguration((_, configuration) =>
            {
                var salt = new byte[16];
                var hash = Rfc2898DeriveBytes.Pbkdf2(Password, salt, 600_000, HashAlgorithmName.SHA256, 32);
                var stored = Convert.ToBase64String([.. salt, .. hash]);
                var settings = new Dictionary<string, string?>
                {
                    ["Server:Jwt:Secret"] = "local-host-modules-integration-test-signing-secret",
                    ["Server:Snapshots:RestoreOnStart"] = "false",
                    ["Server:Snapshots:SnapshotOnStop"] = "false",
                    ["LocalGames:Players:0"] = "p1",
                    ["LocalGames:Players:1"] = "p2",
                    ["PlayerTokenIssuance:Accounts:alice:PlayerId"] = "p1",
                    ["PlayerTokenIssuance:Accounts:alice:PasswordHash"] = stored,
                    ["PlayerTokenIssuance:Accounts:bob:PlayerId"] = "p2",
                    ["PlayerTokenIssuance:Accounts:bob:PasswordHash"] = stored,
                    ["PlayerTokenIssuance:Lifetime"] = "01:00:00",
                    ["Server:GamePlugins:SharedAssemblies:BattleContracts"] = typeof(BattleOutcome).Assembly.Location
                };
                foreach (var (package, project) in BattlePackages)
                    settings["Server:GamePlugins:Packages:" + package] = "TestPlugins/" + project + ".dll";
                configuration.AddInMemoryCollection(settings);
            });
        }
    }
}
