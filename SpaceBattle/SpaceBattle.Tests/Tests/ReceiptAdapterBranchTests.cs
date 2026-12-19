using System.Text.Json;
using System.Text.Json.Nodes;
using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class ReceiptAdapterBranchTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_Failing_Recovery_Is_Reported_With_The_Original_Command_Error_When_Present(bool commandRan)
    {
        var error = new InvalidOperationException("command failed");
        var failedRecovery = new IOException("recovery failed");
        var inner = new Mock<IErrorRecovery>();
        inner.Setup(policy => policy.Execute(It.IsAny<Action>())).Callback((Action execute) =>
        {
            if (commandRan) Assert.Same(error, Assert.Throws<InvalidOperationException>(() => execute()));
            throw failedRecovery;
        });
        Exception? observed = null;
        var started = 0;
        var recovery = Assert.IsAssignableFrom<IErrorRecovery>(ExtensionDependencyBranchTests.CreateLib("ReportingErrorRecovery",
            [inner.Object, (Action)(() => started++), (Action<Exception?>)(failure => observed = failure)]));

        Assert.Same(failedRecovery, Assert.Throws<IOException>(() => recovery.Execute(() => throw error)));
        Assert.Same(commandRan ? error : failedRecovery, observed);
        Assert.Equal(1, started);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Receipt_Serializer_Leaves_Commands_Outside_Its_Message_Contract_Untouched(bool interpret)
    {
        var message = new Message("game", "Record", JsonSerializer.SerializeToElement(1));
        ICommand plain = interpret ? new InterpretMessageCommand(Mock.Of<IMessageInterpreter>(), message) : new CallbackCommand(() => { });
        var json = new JsonObject { ["orderId"] = Guid.NewGuid() };
        var core = new Mock<ICommandSerializer>();
        core.Setup(serializer => serializer.Read(json)).Returns(plain);
        core.Setup(serializer => serializer.Write(plain)).Returns(() => new JsonObject());
        core.Setup(serializer => serializer.Handles(plain)).Returns(true);
        core.SetupGet(serializer => serializer.Tag).Returns("plain");
        var decorator = Assert.IsAssignableFrom<ICommandSerializer>(ExtensionDependencyBranchTests.CreateLib("ReceiptCommandSerializer", [core.Object]));

        Assert.Equal("plain", decorator.Tag);
        Assert.True(decorator.Handles(plain));
        Assert.Same(plain, decorator.Read(json));
        Assert.Null(decorator.Write(plain)["orderId"]);
    }

    [Fact]
    public void Alternate_Message_Command_Roundtrips_An_Alternate_Tracked_Message()
    {
        var id = Guid.NewGuid();
        var tracked = new Mock<ITrackedOrderMessage>();
        tracked.SetupGet(value => value.OrderId).Returns(id);
        tracked.SetupGet(value => value.PlayerId).Returns("author");
        var command = new Mock<IMessageCommand>();
        command.SetupGet(value => value.Message).Returns(tracked.Object);

        var restored = new Mock<IMessageCommand>();
        restored.SetupGet(value => value.Message).Returns(tracked.Object);
        var rebound = new Mock<IMessageCommand>();
        restored.Setup(value => value.WithMessage(It.Is<ITrackedOrderMessage>(message =>
            message.OrderId == id && message.PlayerId == "author"))).Returns(rebound.Object);
        var core = new AuthenticatedCommandSerializer(Mock.Of<IMessageInterpreter>(),
            message => new JsonObject { ["author"] = message.PlayerId }, _ => tracked.Object,
            (_, _) => restored.Object);
        var decorator = Assert.IsAssignableFrom<ICommandSerializer>(
            ExtensionDependencyBranchTests.CreateLib("ReceiptCommandSerializer", [core]));
        var serializer = new CommandJsonSerializer([decorator]);

        var snapshot = serializer.Write(command.Object);

        Assert.Equal("author", snapshot["author"]!.GetValue<string>());
        Assert.Equal(id, snapshot["orderId"]!.GetValue<Guid>());
        Assert.Same(rebound.Object, serializer.Read(snapshot));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Authenticated_Command_Serializer_Rejects_An_Unrelated_Command(bool interpret)
    {
        var interpreter = Mock.Of<IMessageInterpreter>();
        var serializer = new AuthenticatedCommandSerializer(interpreter,
            _ => throw new InvalidOperationException("Unexpected writer"),
            _ => throw new InvalidOperationException("Unexpected reader"),
            (inner, message) => new InterpretMessageCommand(inner, message));
        ICommand plain = interpret
            ? new InterpretMessageCommand(interpreter, new Message("game", "Record", JsonSerializer.SerializeToElement(1)))
            : new CallbackCommand(() => { });

        Assert.False(serializer.Handles(plain));
        Assert.Throws<ArgumentException>(() => serializer.Write(plain));
    }

    [Fact]
    public void Order_Tracking_Invokes_The_Original_Receiver_For_Ordinary_Submission()
    {
        var receiver = new Mock<IMessageReceiver>();
        var book = new Mock<IOrderReceiptBook>(MockBehavior.Strict);
        var adapter = Assert.IsAssignableFrom<IOrderMessageReceiver>(ExtensionDependencyBranchTests.CreateLib("OrderTrackingReceiver",
            [receiver.Object, (Func<Func<IMessage, PlayerIdentity, IMessage>, IMessageReceiver>)(_ => throw new InvalidOperationException()),
                (Func<IMessage, PlayerIdentity, IMessage>)((message, _) => message), book.Object, (Func<IMessage, bool>)(_ => true)]));

        adapter.Receive("original order text");
        receiver.Verify(value => value.Receive("original order text"), Times.Once);
        book.VerifyNoOtherCalls();
    }

    [Fact]
    public void Tracking_Abandons_A_Receipt_If_The_Receiver_Fails_After_Authentication()
    {
        var identity = new PlayerIdentity("player", "game", false);
        var message = new Message("game", FleetOrderCommand.Name, JsonSerializer.SerializeToElement(new { id = "ship" }));
        var failure = new IOException("order rejected by receiver");
        var id = Guid.NewGuid();
        var book = new Mock<IOrderReceiptBook>(MockBehavior.Strict);
        book.Setup(value => value.Begin(identity)).Returns(id);
        book.Setup(value => value.Abandon(id));
        Func<Func<IMessage, PlayerIdentity, IMessage>, IMessageReceiver> create = decorate =>
        {
            var receiver = new Mock<IMessageReceiver>();
            receiver.Setup(value => value.Receive("order")).Callback(() =>
            {
                decorate(message, identity);
                throw failure;
            });
            return receiver.Object;
        };
        var adapter = Assert.IsAssignableFrom<IOrderMessageReceiver>(ExtensionDependencyBranchTests.CreateLib("OrderTrackingReceiver",
            [Mock.Of<IMessageReceiver>(), create, (Func<IMessage, PlayerIdentity, IMessage>)((value, player) =>
                new AuthenticatedMessage(value, player.PlayerId)), book.Object, (Func<IMessage, bool>)(_ => true)]));

        Assert.Same(failure, Assert.Throws<IOException>(() => adapter.ReceiveWithReceipt("order")));
        book.Verify(value => value.Abandon(id), Times.Once);
    }

    [Fact]
    public void Tracking_Rejects_A_Submitter_That_Fails_To_Authenticate_The_Order()
    {
        var identity = new PlayerIdentity("player", "game", false);
        var message = new Message("game", FleetOrderCommand.Name, JsonSerializer.SerializeToElement(new { id = "ship" }));
        var book = new Mock<IOrderReceiptBook>(MockBehavior.Strict);
        Func<Func<IMessage, PlayerIdentity, IMessage>, IMessageReceiver> create = decorate =>
        {
            var mock = new Mock<IMessageReceiver>();
            mock.Setup(value => value.Receive(It.IsAny<string>())).Callback(() => decorate(message, identity));
            return mock.Object;
        };
        var adapter = Assert.IsAssignableFrom<IOrderMessageReceiver>(ExtensionDependencyBranchTests.CreateLib("OrderTrackingReceiver",
            [Mock.Of<IMessageReceiver>(), create, (Func<IMessage, PlayerIdentity, IMessage>)((value, _) => value),
                book.Object, (Func<IMessage, bool>)(_ => true)]));

        Assert.Throws<InvalidOperationException>(() => adapter.ReceiveWithReceipt("order"));
        book.VerifyNoOtherCalls();
    }

    [Fact]
    public void A_Program_Order_With_An_Untracked_Receiver_Uses_The_Explicit_Mapper()
    {
        var player = new PlayerIdentity("player", "game", false);
        var order = new ProgramOrder("ship", "Rotation", null);
        var game = new Mock<IPlayerProgramGame>();
        var receiver = new Mock<IMessageReceiver>(MockBehavior.Strict);
        receiver.Setup(value => value.Receive(It.IsAny<string>()));
        var adapter = new ReceiptPlayerProgramGame(game.Object, _ => receiver.Object, new FleetProgramOrderMapper());

        Assert.Null(adapter.SendOrderWithReceipt(player, order));
        adapter.SendOrder(player, order);
        receiver.Verify(value => value.Receive(It.IsAny<string>()), Times.Exactly(2));
        receiver.VerifyNoOtherCalls();
    }

    [Fact]
    public void A_Standard_Program_Sender_Preserves_The_Authenticated_Receiver_Without_Receipts()
    {
        var player = new PlayerIdentity("p1", "demo", false);
        var receiver = new Mock<IMessageReceiver>();
        var sender = new ProgramOrderSender(identity =>
        {
            Assert.Same(player, identity);
            return receiver.Object;
        }, new FleetProgramOrderMapper());

        Assert.Null(sender.SendOrderWithReceipt(player, new ProgramOrder("s1", "Rotation", null)));
        receiver.Verify(target => target.Receive(It.Is<string>(text => text.Contains("\"gameId\":\"demo\"") &&
            text.Contains("\"id\":\"s1\""))), Times.Once);
    }
}
