using System.Net;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleFeedbackHttpTests
{
    [Fact]
    public async Task Program_Endpoint_Uses_The_Registered_Reader_And_Sender_With_Feedback_Enabled()
    {
        var turns = new Mock<IProgramTurnReader>();
        turns.Setup(reader => reader.ReadTurn(It.IsAny<PlayerIdentity>(), It.IsAny<CancellationToken>()))
            .Returns((PlayerIdentity player, CancellationToken _) =>
                Task.FromResult(new ProgramTurn(player.GameId, player.PlayerId)
                {
                    Data = new() { ["ships"] = System.Text.Json.JsonSerializer.SerializeToElement(
                        new[] { new ProgramShip("s1", "Ship", [0, 0], 0, 5, 2) }, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)) }
                }));
        var orders = new Mock<IProgramOrderSender>();
        await using var factory = new Factory
        {
            RegisterProjections = services =>
            {
                services.AddShared(turns.Object);
                services.AddShared(orders.Object);
            }
        };
        using var player = Player(factory, "p1");
        using var uploaded = await player.PutAsync("/players/me/program/test-language", new StringContent("rotate"));
        Assert.Equal(HttpStatusCode.NoContent, uploaded.StatusCode);
        using var response = await player.PostAsync(Path + "/program/run", null);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Null(response.Headers.Location);
        turns.Verify(reader => reader.ReadTurn(It.Is<PlayerIdentity>(value => value.PlayerId == "p1" && value.GameId == GameId),
            It.IsAny<CancellationToken>()), Times.Once);
        orders.Verify(sender => sender.SendOrder(It.Is<PlayerIdentity>(value => value.PlayerId == "p1" && value.GameId == GameId),
            It.Is<ProgramOrder>(order => order.Id == "s1" && order.Action == "Rotation")), Times.Once);
    }
}
