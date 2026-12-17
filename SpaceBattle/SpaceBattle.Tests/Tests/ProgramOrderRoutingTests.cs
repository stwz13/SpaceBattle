using System.Text.Json;
using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class ProgramOrderRoutingTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sender_And_Receipt_Adapter_Use_The_Configured_Command_Once(bool adapt)
    {
        var player = new PlayerIdentity("p1", "board", false);
        var order = new ProgramOrder("piece", "Advance", null);
        var mapper = new Mock<IProgramOrderMapper>(MockBehavior.Strict);
        mapper.Setup(m => m.Map(player, order)).Returns(new ProgramOrderPayload("Step",
            JsonSerializer.SerializeToElement(new { piece = order.Id })));
        var receipt = Guid.NewGuid();
        var receiver = new Mock<IOrderMessageReceiver>(MockBehavior.Strict);
        receiver.Setup(r => r.ReceiveWithReceipt(It.IsAny<string>())).Returns((string text) =>
        {
            var message = new JsonMessageParser().Parse(text);
            Assert.Equal(player.GameId, message.GameId);
            Assert.Equal("Step", message.Command);
            Assert.Equal("piece", message.Args.GetProperty("piece").GetString());
            return (Guid?)receipt;
        });
        ITrackedProgramOrderSender sender = adapt
            ? new ReceiptPlayerProgramGame(Mock.Of<IPlayerProgramGame>(), _ => receiver.Object, mapper.Object)
            : new ProgramOrderSender(_ => receiver.Object, mapper.Object);
        Assert.Equal(receipt, sender.SendOrderWithReceipt(player, order));
        mapper.Verify(m => m.Map(player, order), Times.Once);
        receiver.Verify(r => r.ReceiveWithReceipt(It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public void Legacy_Sender_Preserves_Fleet_Json_With_And_Without_Roles()
    {
        var player = new PlayerIdentity("p1", "duel", false);
        var messages = new List<string>();
        var receiver = new Mock<IMessageReceiver>();
        receiver.Setup(r => r.Receive(It.IsAny<string>())).Callback<string>(messages.Add);
        var sender = FleetProgramOrderMapper.CreateLegacy(() => new ProgramOrderSender(_ => receiver.Object));
        sender.SendOrder(player, new ProgramOrder("s1", "Move", null));
        sender.SendOrder(player, new ProgramOrder("t1", "Refuel", new Dictionary<string, string> { ["Target"] = "s1" }));
        Assert.Equal("""{"gameId":"duel","command":"FleetOrder","args":{"id":"s1","action":"Move"}}""", messages[0]);
        Assert.Equal("""{"gameId":"duel","command":"FleetOrder","args":{"id":"t1","action":"Refuel","roles":{"Target":"s1"}}}""", messages[1]);
    }

    [Fact]
    public void Missing_Mappers_Are_Rejected_Before_Receiving_Orders()
    {
        Assert.Throws<ArgumentNullException>("mapper", () => new ProgramOrderSender(_ => Mock.Of<IMessageReceiver>(), null!));
        Assert.Throws<ArgumentNullException>("mapper", () => new ReceiptPlayerProgramGame(
            Mock.Of<IPlayerProgramGame>(), _ => Mock.Of<IMessageReceiver>(), null!));
    }
}
