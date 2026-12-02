using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleFeedbackHttpTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task The_Run_Endpoint_Uses_Default_Dispatch_When_Receipt_Support_Is_Unavailable(bool extensionEnabled, bool hasOrder)
    {
        const string languageName = "untracked-language";
        var game = new Mock<IPlayerProgramGame>();
        game.Setup(value => value.ReadTurn(It.IsAny<PlayerIdentity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProgramTurn(GameId, "p1", []));
        var language = new Mock<IPlayerProgramLanguage>();
        language.SetupGet(value => value.Name).Returns(languageName);
        language.Setup(value => value.Run(It.IsAny<string>(), It.IsAny<ProgramTurn>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(hasOrder ? "{\"id\":\"s1\",\"action\":\"Rotation\"}" : "null");

        await using var factory = new Factory();
        await using var host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            if (!extensionEnabled) services.RemoveAll<IHttpProgramOrderSubmission>();
            services.AddSingleton(game.Object);
            services.AddSingleton(language.Object);
        }));
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AuthenticationTests.Token("p1", GameId));
        using var upload = await client.PutAsync($"/players/me/program/{languageName}", new StringContent("test program"));
        Assert.Equal(HttpStatusCode.NoContent, upload.StatusCode);
        using var run = await client.PostAsync(Path + "/program/run", null);
        Assert.Equal(hasOrder ? HttpStatusCode.Accepted : HttpStatusCode.NoContent, run.StatusCode);
        Assert.Null(run.Headers.Location);
        game.Verify(value => value.SendOrder(It.Is<PlayerIdentity>(player => player.PlayerId == "p1"),
            It.Is<ProgramOrder>(order => order.Id == "s1" && order.Action == "Rotation")), hasOrder ? Times.Once() : Times.Never());
    }

    [Fact]
    public async Task A_Result_Archived_While_The_Host_Disappears_Is_Returned_From_The_Archive()
    {
        var outcome = new BattleOutcome(true, true, "p1");
        var archive = new Mock<IBattleResultStore>();
        archive.SetupSequence(value => value.Find(GameId)).Returns((BattleOutcome?)null).Returns(outcome);
        await using var factory = new Factory { Archive = archive.Object };
        using var player = Player(factory, "p1");

        Assert.Equal(outcome, await player.GetFromJsonAsync<BattleOutcome>(Path + "/result"));
        archive.Verify(value => value.Find(GameId), Times.Exactly(2));
    }
}
