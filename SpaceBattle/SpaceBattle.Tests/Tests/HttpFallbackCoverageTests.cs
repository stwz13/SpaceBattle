using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class HttpFallbackCoverageTests
{
    [Theory]
    [InlineData("null", HttpStatusCode.BadRequest)]
    [InlineData("[\"p\"]", HttpStatusCode.ServiceUnavailable)]
    public async Task Lobby_Route_Rejects_Missing_Rosters_And_Reports_Overload(string roster, HttpStatusCode expected)
    {
        var rooms = new Mock<IGameRuleRooms>(MockBehavior.Strict);
        rooms.Setup(value => value.Create("pending", "p", It.Is<string[]>(players => players.Length == 1 && players[0] == "p")))
            .Throws(new ServerOverloadedException("no capacity"));
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.json");
        try
        {
            await using var stock = new ServerHostTests.ConfiguredFactory(path);
            await using var factory = stock.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.AddShared(rooms.Object)));
            using var client = factory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AuthenticationTests.Token("p", "pending"));
            using var body = new StringContent(roster, Encoding.UTF8, "application/json");

            using var response = await client.PostAsync("/games/pending/rules/lobby", body);

            Assert.Equal(expected, response.StatusCode);
            rooms.Verify(value => value.Create("pending", "p", It.IsAny<string[]>()),
                expected == HttpStatusCode.BadRequest ? Times.Never() : Times.Once());
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData("p", "invalid!")]
    [InlineData("p", "AA==")]
    [InlineData(" ", "AA==")]
    public void An_Invalid_Player_Account_Is_Rejected_When_Resolving_The_Configured_Verifier(string player, string hash)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["PlayerTokenIssuance:Accounts:alice:PlayerId"] = player,
            ["PlayerTokenIssuance:Accounts:alice:PasswordHash"] = hash
        }).Build();
        var services = new ServiceCollection();
        FixtureComposition.Configure(services, configuration);
        using var provider = services.BuildServiceProvider();

        var error = Assert.ThrowsAny<ArgumentException>(() => provider.GetRequiredService<IPlayerCredentialVerifier>());

        if (string.IsNullOrWhiteSpace(player)) Assert.Equal("options.PlayerId", error.ParamName);
        else Assert.Contains("password hash", error.Message);
    }

    [Fact]
    public void Lobby_creation_requires_membership_and_preserves_the_original_room_on_conflict()
    {
        var rooms = new GameRuleRooms(new GameRuleParameterCatalog([]));
        Assert.Throws<ArgumentNullException>(() => ((IGameStartBinding)rooms).Bind(null!));
        Assert.Throws<UnauthorizedAccessException>(() => rooms.Create("demo", "other", ["p"]));
        Assert.Throws<KeyNotFoundException>(() => rooms.Find("demo"));
        rooms.Create("demo", "p", ["p"]);
        var original = rooms.Find("demo");
        Assert.Throws<InvalidOperationException>(() => rooms.Create("demo", "other", ["other"]));
        Assert.Same(original, rooms.Find("demo"));
        Assert.Throws<ArgumentNullException>("parameters", () =>
            new GameRulesLobby("demo", ["p"], (IGameRuleValidation)null!));
        Assert.Throws<ArgumentNullException>("policy", () =>
            new GameRulesLobby("demo", ["p"], new GameRuleParameterCatalog([]), null!, []));
    }

    [Fact]
    public void A_Lobby_Without_A_Starter_Cannot_Begin_A_Game()
    {
        var catalog = new GameRuleParameterCatalog([]);
        IGameRuleRooms rooms = new GameRuleRooms(catalog);
        rooms.Create("demo", "p", ["p"]);

        var error = Assert.Throws<InvalidOperationException>(() => rooms.Start("demo", "p", 1));

        Assert.Contains("not configured", error.Message);
        Assert.NotNull(rooms.Find("demo"));
        Assert.Throws<ArgumentNullException>("createRoom", () => new GameRuleRooms((Func<string, IEnumerable<string>, IGameRulesRoom>)null!));
    }
    [Theory]
    [InlineData("application/json")]
    [InlineData("application/vnd.spacebattle+json")]
    [InlineData(null)]
    public async Task Message_Route_Uses_The_Standard_Receiver_Without_An_Http_Extension(string? mediaType)
    {
        await using var fixture = new RuntimeFixture(1);
        HttpApiTests.Configure(fixture);
        var host = fixture.Runtime.Start("game");
        await using var stock = new GameApiFactory(fixture);
        await using var factory = stock.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.RemoveAll<IHttpMessageSubmission>()));
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/messages")
        {
            Content = new StringContent("""{"gameId":"game","command":"Record","args":17}""", Encoding.UTF8)
        };
        request.Content.Headers.ContentType = mediaType is null ? null : new MediaTypeHeaderValue(mediaType);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", AuthenticationTests.Token("p", "game"));

        using var result = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Accepted, result.StatusCode);
        await host.Enqueue(() => { }).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(("game", 17), Assert.Single(fixture.Seen));
    }

    [Theory]
    [InlineData("sent", HttpStatusCode.Accepted)]
    [InlineData("skipped", HttpStatusCode.NoContent)]
    [InlineData("invalid", HttpStatusCode.BadRequest)]
    public async Task Program_Route_Preserves_Dispatch_Outcomes_Without_Http_Extensions(string result, HttpStatusCode expected)
    {
        var flow = new Mock<IProgramOrderFlow>(MockBehavior.Strict);
        var order = result == "sent" ? new ProgramOrder("s1", "Rotation", null) : null;
        var read = flow.Setup(value => value.ReadOrder(It.IsAny<PlayerIdentity>(), It.IsAny<CancellationToken>()));
        if (result == "invalid") read.ThrowsAsync(new MessageFormatException("invalid order"));
        else
        {
            read.ReturnsAsync(order);
            flow.Setup(value => value.Dispatch(It.IsAny<PlayerIdentity>(), order)).Returns(order is not null);
        }

        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.json");
        try
        {
            await using var stock = new ServerHostTests.ConfiguredFactory(path);
            await using var factory = stock.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IHttpProgramOrderSubmission>();
                services.AddShared(flow.Object);
            }));
            using var client = factory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AuthenticationTests.Token("p", "demo"));

            using var response = await client.PostAsync("/games/demo/program/run", null);

            Assert.Equal(expected, response.StatusCode);
            flow.VerifyAll();
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task A_Game_Without_Battle_Progress_Returns_No_Result_Through_The_Standard_Reader()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.json");
        try
        {
            await using var stock = new ServerHostTests.ConfiguredFactory(path);
            await using var factory = stock.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            {
            }));
            using var client = factory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AuthenticationTests.Token("p", "demo"));

            using var response = await client.GetAsync("/games/demo/result");

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
        finally { File.Delete(path); }
    }
}
