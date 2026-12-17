using System.Text.Json;
using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class PlayerProgramCompatibilityCoverageTests
{
    [Fact]
    public void Requesting_A_Receipt_Still_Dispatches_An_Order_Through_An_Untracked_Sender()
    {
        var sender = new Mock<IProgramOrderSender>(MockBehavior.Strict);
        var player = new PlayerIdentity("p", "game", false);
        var order = new ProgramOrder("ship-1", "Rotation", null);
        sender.Setup(value => value.SendOrder(player, order));
        ITrackedPlayerProgramGame game = new PlayerProgramGame(Mock.Of<IProgramTurnReader>(), sender.Object);

        Assert.Null(game.SendOrderWithReceipt(player, order));

        sender.Verify(value => value.SendOrder(player, order), Times.Once());
    }

    [Fact]
    public void Legacy_Game_And_Direct_Sender_Preserve_A_Tracked_Order_Receipt()
    {
        var player = new PlayerIdentity("p", "game", false);
        var order = new ProgramOrder("ship-1", "Rotation", null);
        var receipt = Guid.NewGuid();
        var receiver = new Mock<IOrderMessageReceiver>(MockBehavior.Strict);
        receiver.Setup(value => value.ReceiveWithReceipt(It.IsAny<string>())).Returns((string text) =>
        {
            using var request = JsonDocument.Parse(text);
            Assert.Equal("game", request.RootElement.GetProperty("gameId").GetString());
            Assert.Equal("ship-1", request.RootElement.GetProperty("args").GetProperty("id").GetString());
            return receipt;
        });
        var server = new Mock<IServerApplication>(MockBehavior.Strict);
        server.Setup(value => value.Receiver(player)).Returns(receiver.Object);

        var game = new PlayerProgramGame(Mock.Of<IProgramTurnReader>(), new ProgramOrderSender(server.Object.Receiver, new FleetProgramOrderMapper()));

        Assert.Equal(receipt, game.SendOrderWithReceipt(player, order));
        receiver.Verify(value => value.ReceiveWithReceipt(It.IsAny<string>()), Times.Once());
    }

    [Fact]
    public void Receipt_Decorator_Dispatches_Orders_Through_An_Untracked_Receiver()
    {
        var player = new PlayerIdentity("p", "game", false);
        var order = new ProgramOrder("ship-1", "Rotation", null);
        var inner = new Mock<IPlayerProgramGame>(MockBehavior.Strict);
        var receiver = new Mock<IMessageReceiver>();
        var receipts = new ReceiptPlayerProgramGame(inner.Object, _ => receiver.Object, new FleetProgramOrderMapper());

        receipts.SendOrder(player, order);
        Assert.Null(receipts.SendOrderWithReceipt(player, order));

        receiver.Verify(value => value.Receive(It.IsAny<string>()), Times.Exactly(2));
    }
}
