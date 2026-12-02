using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleFeedbackHttpTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Receipt_Selection_Is_Applied_To_The_Same_Message_Route(bool alternate)
    {
        var policy = new Mock<IOrderReceiptSelection>();
        policy.Setup(selection => selection.Tracks(It.IsAny<IMessage>())).Returns(true);
        await using var factory = new Factory
        {
            RegisterErrorActions = services =>
            {
                if (alternate) services.AddSingleton(policy.Object);
            }
        };
        using var player = Player(factory, "p1");
        var runtime = factory.Services.GetRequiredService<IServerApplication>().Runtime;
        var host = runtime.Start(GameId);

        using var submitted = await player.PostAsJsonAsync("/messages", new
        {
            gameId = GameId, command = "CreateItem", args = new
            {
                id = "unaffiliated", kind = "Ship",
                properties = new Dictionary<string, object> { ["Owner"] = new { type = "string", value = "p1" } }
            }
        });

        Assert.Equal(HttpStatusCode.Accepted, submitted.StatusCode);
        if (alternate)
        {
            var receipt = await Settled(player, await ReadLocation(submitted));
            Assert.Equal(OrderExecutionStatus.Executed, receipt.Status);
            policy.Verify(selection => selection.Tracks(It.Is<IAuthenticatedMessage>(message =>
                message.Command == "CreateItem" && message.PlayerId == "p1")), Times.Once);
        }
        else Assert.Null(submitted.Headers.Location);
        await host.Enqueue(() => Assert.Equal("unaffiliated", App.Ioc
            .Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage).Get("unaffiliated")
            .GetProperty(SerializationDependencies.IdProperty))).WaitAsync(Timeout);
    }
}
