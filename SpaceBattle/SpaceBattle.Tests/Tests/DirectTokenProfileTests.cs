using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using SpaceBattle.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class DirectTokenProfileTests
{
    [Fact]
    public void Missing_Or_Null_Provider_Fails_Before_Command_Registration()
    {
        var options = new BattleOptions { ModuleSettings = new JwtOptions { Secret = AuthenticationTests.Secret }.AsSettings() };
        var configured = false;
        var error = Assert.Throws<InvalidOperationException>(() =>
            TestServerComposition.Create(options, configureCommands: () => configured = true));
        Assert.Contains("no player token validator", error.Message);
        Assert.Throws<InvalidOperationException>(() =>
            TestServerComposition.Create(options, null, () => configured = true, null, [], GameInputFacade.Default, null, _ => null!));
        Assert.False(configured);
    }

    [Fact]
    public void Explicit_Validator_Takes_Priority_Over_The_Direct_Jwt_Profile()
    {
        var validator = Mock.Of<IPlayerTokenValidator>();
        var app = TestJwtComposition.Create(new BattleOptions(), modules: [new Session(validator)]);
        Assert.Same(validator, app.Tokens);
    }

    private sealed class Session(IPlayerTokenValidator validator) : IBattleExtension
    {
        public void Configure(BattleExtensionRegistration registration) => registration.UseTokenValidator(validator);
    }

    [Fact]
    public async Task Http_Rejects_Ambiguous_Providers_Before_Accepting_Requests()
    {
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration["Server:Jwt:Secret"] = AuthenticationTests.Secret;
        builder.Configuration["Server:Snapshots:SnapshotPath"] = path;
        HttpFixture.Configure(builder.Services);
        FixtureComposition.Configure(builder.Services, builder.Configuration);
        builder.Services.AddSingleton<IPlayerTokenValidatorFactory, JwtValidatorFactory>();
        await using var app = builder.Build();
        Assert.Collection(app.Services.GetServices<IPlayerTokenValidatorFactory>(),
            first => Assert.IsType<JwtValidatorFactory>(first), second => Assert.IsType<JwtValidatorFactory>(second));
        await Assert.ThrowsAsync<InvalidOperationException>(() => app.StartAsync());
        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task Legacy_Profile_Checks_Issuer_And_Audience_On_Direct_Start()
    {
        var application = TestJwtComposition.Create(new BattleOptions { ModuleSettings = new JwtOptions { Secret = AuthenticationTests.Secret, Issuer = "issuer", Audience = "audience" }.AsSettings() });
        var accepted = await application.Tokens.Validate(AuthenticationTests.Token("p", "board",
            issuer: "issuer", audience: "audience"));
        Assert.Equal("p", accepted.PlayerId);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            application.Tokens.Validate(AuthenticationTests.Token("p", "board")));
    }
}
