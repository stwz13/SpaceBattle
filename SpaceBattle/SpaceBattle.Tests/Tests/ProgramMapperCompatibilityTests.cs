using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class ProgramMapperCompatibilityTests
{
    private static readonly PlayerIdentity Player = new("a", "arena", false);
    private static readonly ProgramOrder Order = new("ship", "Move", null);

    [Fact]
    public void Missing_Profile_Fails_At_Construction_And_Nested_Profiles_Restore_The_Outer_Mapper()
    {
        var receiver = new Mock<IOrderMessageReceiver>(MockBehavior.Strict);
        receiver.Setup(r => r.ReceiveWithReceipt(It.IsAny<string>())).Returns((string text) =>
        {
            Assert.Equal("FleetOrder", new JsonMessageParser().Parse(text).Command);
            return (Guid?)null;
        });
        ReceiptPlayerProgramGame Create() => new(Mock.Of<IPlayerProgramGame>(), _ => receiver.Object);
        var adapter = FleetProgramOrderMapper.CreateLegacy(() =>
        {
            Assert.Throws<FormatException>(() => LegacyProgramOrders.Create<ProgramOrderSender>(
                new NamedProgramOrderMapper("Step"), () => throw new FormatException()));
            return Create();
        });

        Assert.Contains("IProgramOrderMapper", Assert.Throws<InvalidOperationException>(Create).Message);
        Assert.Throws<InvalidOperationException>(() => new ProgramOrderSender(_ => receiver.Object));
        Assert.Null(adapter.SendOrderWithReceipt(Player, Order));
        receiver.Verify(r => r.ReceiveWithReceipt(It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task Configured_Receipt_Adapter_Uses_The_Same_Mapper_Even_Without_Receipt_Support()
    {
        var reader = new Mock<IPlayerProgramGame>(MockBehavior.Strict);
        var turn = new ProgramTurn(Player.GameId, Player.PlayerId);
        reader.Setup(g => g.ReadTurn(Player, default)).ReturnsAsync(turn);
        var target = new Mock<IMessageReceiver>(MockBehavior.Strict);
        var commands = new List<string>();
        target.Setup(r => r.Receive(It.IsAny<string>())).Callback<string>(text =>
            commands.Add(new JsonMessageParser().Parse(text).Command));
        var adapter = new ReceiptPlayerProgramGame(reader.Object, _ => target.Object, new NamedProgramOrderMapper("Step"));

        Assert.Same(turn, await adapter.ReadTurn(Player, default));
        adapter.SendOrder(Player, Order);
        Assert.Null(adapter.SendOrderWithReceipt(Player, Order));
        Assert.Equal(["Step", "Step"], commands);
    }
}
