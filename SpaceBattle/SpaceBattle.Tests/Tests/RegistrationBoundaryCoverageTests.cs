using App;
using App.Scopes;
using Moq;
using SpaceBattle.Lib;
using System.Text.Json;
using Command = SpaceBattle.Lib.ICommand;

namespace SpaceBattle.Tests;

public sealed class RegistrationBoundaryCoverageTests
{
    [Fact]
    public void A_Public_Battle_Module_Can_Be_Composed_With_The_Stock_Clock_And_Limits()
    {
        var ships = new BattleShipKindClassifier(["Ship"]);
        var detector = new SegmentProjectileCollisionDetector();

        Assert.IsType<BattleSimulationModule>(new BattleSimulationModule(ships, detector));
        Assert.IsType<BattleSimulationModule>(new BattleSimulationModule(ships, detector, 1, [], []));
        Assert.IsType<BattleSimulationModule>(new BattleSimulationModule(ships, detector, 1, [], [], null, []));
        Assert.Throws<ArgumentNullException>("createProgress", () =>
            new BattleSimulationModule(ships, detector, new ProjectileLifetimeFactory(1), [], [], null, [], TimeProvider.System, null!));
    }

    [Fact]
    public void The_Starting_Fleet_Rule_Validates_Through_The_Legacy_Catalog_Contract()
    {
        var catalog = StartingFleetCatalog.Load(StartingFleetCatalog.DefaultPath, ["Ship", "Tanker"]);
        var parameter = new StartingFleetParameter(catalog);
        using var proposal = JsonDocument.Parse("""{"fleets":{"first":["fighter"],"second":["fighter"]}}""");

        parameter.Validate(proposal.RootElement);
        parameter.ValidateRoster(proposal.RootElement, ["first", "second"]);
        Assert.Throws<ArgumentNullException>("planner", () => StartingFleetParameter.FromPlanner(null!));

        new InitCommand().Execute();
        using var scope = new GameScope(Ioc.Resolve<object>("IoC.Scope.Create")).Enter();
        parameter.Install(proposal.RootElement);
        var create = MessageDependencies.CommandKey(ItemDependencies.CreateCommandKey);
        Assert.Throws<ArgumentException>(() => Ioc.Resolve<Command>(create, "not a message"));
        Assert.Throws<ArgumentException>(() => Ioc.Resolve<Command>(create, RuntimeFixture.Message("game", 1), 2));
    }

    [Fact]
    public void A_Catalog_Without_An_Object_Schema_Still_Processes_Its_Known_Handlers()
    {
        var handler = new Mock<IGameRuleParameter>(MockBehavior.Strict);
        handler.SetupGet(value => value.Name).Returns("Known");
        handler.Setup(value => value.Validate(It.Is<JsonElement>(value => value.GetInt32() == 5)));
        handler.Setup(value => value.Install(It.Is<JsonElement>(value => value.GetInt32() == 5)));
        var catalog = new GameRuleParameterCatalog([handler.Object]);
        var known = JsonSerializer.SerializeToElement(5);
        var unknown = JsonSerializer.SerializeToElement(true);

        catalog.Install(new Dictionary<string, JsonElement> { ["Known"] = known, ["Future"] = unknown });

        handler.VerifyAll();
    }

    [Fact]
    public void Legacy_Starter_Receives_The_Agreed_Game_Id_And_Rules_Exactly_Once()
    {
        var lifecycle = new Mock<IGameLifecycle>(MockBehavior.Strict);
        var game = Mock.Of<IManagedGame>();
        var host = Mock.Of<IManagedGameHost>();
        lifecycle.Setup(value => value.Start(game)).Returns(host);
        var lobby = new GameRulesLobby("demo", ["p"]);
        var rules = new GameActionRules(new Dictionary<string, string[]>());
        var revision = lobby.Propose("p", rules);
        lobby.Confirm("p", revision);
        var calls = 0;
        var starter = new AgreedGameStarter((id, supplied) =>
        {
            Assert.Equal("demo", id);
            Assert.Same(rules, supplied);
            calls++;
            return game;
        }, lifecycle.Object);

        Assert.Same(host, starter.Start(lobby, "p", revision));
        Assert.Same(host, starter.Start(lobby, "p", revision));
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task Starting_The_Server_Stops_It_Again_If_Game_Restore_Fails()
    {
        var failure = new FormatException("invalid snapshot");
        var server = new Mock<IServer>(MockBehavior.Strict);
        server.Setup(value => value.Start());
        server.Setup(value => value.SoftStop()).Returns(Task.CompletedTask);
        var runtime = new Mock<IGameRuntime>(MockBehavior.Strict);
        runtime.SetupGet(value => value.Server).Returns(server.Object);
        var store = new MemorySnapshotStore(new());
        runtime.Setup(value => value.Restore(store)).ThrowsAsync(failure);
        var application = new ServerApplication(runtime.Object, Mock.Of<IPlayerTokenValidator>(),
            _ => Mock.Of<IMessageReceiver>(), store, new ServerOptions { RestoreOnStart = true }, new object());

        Assert.Same(failure, await Assert.ThrowsAsync<FormatException>(application.Start));

        server.Verify(value => value.Start(), Times.Once());
        server.Verify(value => value.SoftStop(), Times.Once());
    }
}
