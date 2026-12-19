using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class PlayerProgramCompatibilityCoverageTests
{
    [Fact]
    public void Docker_settings_must_be_an_object()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["PlayerPrograms:Docker"] = "invalid"
        }).Build();
        var services = new ServiceCollection();
        new DockerProgramHostModule().Configure(services, config);
        using var provider = services.BuildServiceProvider();
        var error = Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<IProgramSessionLimits>());
        Assert.Contains("Docker", error.Message);
    }

    [Fact]
    public async Task Turn_reader_uses_the_legacy_projection_only_when_the_primary_is_absent()
    {
        await using var fixture = new RuntimeFixture();
        var host = fixture.Runtime.Start("game");
        var reader = ProgramGameComposition.Reader(_ => host);
        var player = new PlayerIdentity("p", "game", false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => reader.ReadTurn(player, CancellationToken.None));
        using (host.Game.Scope.Enter())
            RuntimeFixture.Register(GameProjections.ProgramTurn.Key, _ =>
                (Func<PlayerIdentity, JsonObject?>)(_ => new JsonObject { ["round"] = 4 }));
        var turn = await reader.ReadTurn(player, CancellationToken.None);
        Assert.Equal(4, turn.Data["round"].GetInt32());
    }

    [Fact]
    public void Program_Limits_Require_A_Settings_Object()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["PlayerPrograms:Limits"] = "invalid",
        }).Build();
        var services = new ServiceCollection();
        new PlayerProgramHostModule().Configure(services, configuration);
        using var provider = services.BuildServiceProvider();

        var error = Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<IPlayerProgramLimits>());

        Assert.Equal("Missing player program settings 'Limits'.", error.Message);
    }

    [Fact]
    public async Task Program_Turn_Uses_Trusted_Identifiers_And_Removes_Reserved_Projection_Fields()
    {
        var host = new Mock<IManagedGameHost>();
        host.SetupGet(value => value.State).Returns(GameHostState.Running);
        host.Setup(value => value.Execute(It.IsAny<Action>())).Returns((Action action) =>
        {
            action();
            return Task.CompletedTask;
        });
        Func<string, IGameHost> find = _ => host.Object;
        Func<PlayerIdentity, JsonObject?> project = _ => new JsonObject
        {
            ["GaMeId"] = "foreign-game",
            ["PlayerId"] = "another-player",
            ["fuel"] = 17,
        };
        var reader = Assert.IsAssignableFrom<IProgramTurnReader>(ExtensionDependencyBranchTests.CreateLib(
            typeof(ProgramGameComposition).Assembly, "ProgramTurnReader", [find, project]));

        var turn = await reader.ReadTurn(new PlayerIdentity("p", "game", false), CancellationToken.None);

        Assert.Equal("game", turn.GameId);
        Assert.Equal("p", turn.PlayerId);
        var field = Assert.Single(turn.Data);
        Assert.Equal("fuel", field.Key);
        Assert.Equal(17, field.Value.GetInt32());
    }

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
