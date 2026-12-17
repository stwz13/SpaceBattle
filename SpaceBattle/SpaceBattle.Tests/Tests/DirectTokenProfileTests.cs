using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class DirectTokenProfileTests
{
    [Fact]
    public async Task Legacy_Profile_Checks_Issuer_And_Audience_On_Direct_Start()
    {
        var application = ServerComposition.Create(new ServerOptions
        {
            JwtSecret = AuthenticationTests.Secret, JwtIssuer = "issuer", JwtAudience = "audience"
        });
        var accepted = await application.Tokens.Validate(AuthenticationTests.Token("p", "board",
            issuer: "issuer", audience: "audience"));
        Assert.Equal("p", accepted.PlayerId);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            application.Tokens.Validate(AuthenticationTests.Token("p", "board")));
    }
}
