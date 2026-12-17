using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class ProfileOrderTests
{
    [Fact]
    public void Two_Profiles_Keep_Their_Commands_Receipts_And_Authorization_Separate()
    {
        var order = new ProgramOrder("a1", "Move", new Dictionary<string, string> { ["Target"] = "b1" });
        var owner = new PlayerIdentity("one", "board", false);
        var visitor = new PlayerIdentity("two", "duel", false);
        var receipt = Guid.NewGuid();
        var board = new Mock<IOrderMessageReceiver>(MockBehavior.Strict);
        board.Setup(r => r.ReceiveWithReceipt(It.IsAny<string>())).Returns((string json) =>
        {
            var message = new JsonMessageParser().Parse(json);
            Assert.Equal("Step", message.Command);
            Assert.Equal("board", message.GameId);
            Assert.Equal("b1", message.Args.GetProperty("roles").GetProperty("Target").GetString());
            return (Guid?)receipt;
        });
        var fleet = new Mock<IMessageReceiver>(MockBehavior.Strict);
        fleet.Setup(r => r.Receive(It.IsAny<string>())).Callback<string>(json =>
        {
            var message = new JsonMessageParser().Parse(json);
            Assert.Equal("FleetOrder", message.Command);
            Assert.Equal("duel", message.GameId);
            Assert.Equal("a1", message.Args.GetProperty("id").GetString());
            throw new UnauthorizedAccessException();
        });
        var first = new ProgramOrderSender(p => p == owner ? board.Object : throw new InvalidOperationException(),
            new NamedProgramOrderMapper("Step"));
        var second = new ProgramOrderSender(p => p == visitor ? fleet.Object : throw new InvalidOperationException(),
            new FleetProgramOrderMapper());

        Assert.Throws<UnauthorizedAccessException>(() => second.SendOrder(visitor, order));
        Assert.Equal(receipt, first.SendOrderWithReceipt(owner, order));
        fleet.Verify(r => r.Receive(It.IsAny<string>()), Times.Once);
        board.Verify(r => r.ReceiveWithReceipt(It.IsAny<string>()), Times.Once);
    }
}
