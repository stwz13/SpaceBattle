using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using SpaceBattle.Http;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class TokenAdapterTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Validators_Enforce_The_Same_Game_Boundary_With_Issuance_Disabled(bool alternative)
    {
        const string body = """{"gameId":"demo","command":"CreateItem","args":{"kind":"Ship","id":"s","properties":{"Fuel":{"type":"int","value":5},"Owner":{"type":"string","value":"p"}}}}""";
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        var token = alternative ? "opaque-player-session" : AuthenticationTests.Token("p", "demo");
        try
        {
            await using (var standard = new ServerHostTests.ConfiguredFactory(path))
            await using (var host = standard.WithWebHostBuilder(builder =>
            {
                builder.UseSetting("Server:Modules:PlayerTokens", "false");
                if (alternative) builder.UseSetting("Server:Modules:JwtValidation", "false");
                if (alternative) builder.ConfigureServices(services => services.AddSingleton<IBattleExtension>(new Sessions()));
            }))
            {
                using var client = host.CreateClient();
                using var issue = await client.PostAsync("/auth/player-token", null);
                Assert.Equal(HttpStatusCode.NotFound, issue.StatusCode);
                using var missing = await client.PostAsync("/messages", null);
                Assert.Equal(HttpStatusCode.Unauthorized, missing.StatusCode);
                using var invalid = await HttpApiTests.Post(client, body, "unknown");
                Assert.Equal(HttpStatusCode.Unauthorized, invalid.StatusCode);
                using var foreign = await HttpApiTests.Post(client, body.Replace("demo", "other"), token);
                Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);
                using var accepted = await HttpApiTests.Post(client, body, token);
                Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
                var game = host.Services.GetRequiredService<IBattleApplication>().Runtime.Games.Single(g => g.Id == "demo");
                await game.Enqueue(() => { }).WaitAsync(TimeSpan.FromSeconds(10));
            }
            var snapshot = await File.ReadAllTextAsync(path);
            Assert.DoesNotContain(token, snapshot);
            Assert.DoesNotContain(AuthenticationTests.Secret, snapshot);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Server_Rejects_Conflicting_Validators_And_Can_Use_A_Session_Without_A_Jwt_Secret()
    {
        var sessions = new Sessions();
        var options = new BattleOptions();
        Assert.Throws<InvalidOperationException>(() =>
            TestServerComposition.Create(options, null, null, null, [sessions, sessions]));
        var app = TestServerComposition.Create(options, null, null, null, [sessions]);
        Assert.Same(sessions, app.Tokens);
        Assert.Throws<ArgumentNullException>(() => new RegisterIoCDependencyPlayerAuthentication(null!));
    }

    [Fact]
    public async Task Missing_Validation_Fails_At_Startup_Even_When_Issuance_Is_Available()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration["Server:Modules:JwtValidation"] = "false";
        builder.Configuration["Server:Jwt:Secret"] = AuthenticationTests.Secret;
        HttpFixture.Configure(builder.Services);
        FixtureComposition.Configure(builder.Services, builder.Configuration);
        await using var app = builder.Build();
        Assert.NotNull(app.Services.GetRequiredService<IPlayerCredentialVerifier>());
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => app.StartAsync());
        Assert.Contains("no player token validator", error.Message);
    }

    private sealed class Sessions : IBattleExtension, IPlayerTokenValidator
    {
        public void Configure(BattleExtensionRegistration registration) => registration.UseTokenValidator(this);

        public Task<PlayerIdentity> Validate(string token) => token == "opaque-player-session"
            ? Task.FromResult(new PlayerIdentity("p", "demo", false))
            : throw new UnauthorizedAccessException();
    }
}
