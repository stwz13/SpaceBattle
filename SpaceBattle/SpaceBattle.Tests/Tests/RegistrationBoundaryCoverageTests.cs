using App;
using App.Scopes;
using Moq;
using SpaceBattle.Lib;
using System.Text.Json;
using Command = Platform.Runtime.ICommand;

namespace SpaceBattle.Tests;

public sealed class RegistrationBoundaryCoverageTests
{
    [Fact]
    public void Whitelist_rejects_blank_names_before_registration()
    {
        Assert.Throws<ArgumentException>(() => new RegisterIoCDependencyCommandWhitelist(["move", " "]).Execute());
    }

    [Fact]
    public async Task Runtime_factories_reject_extra_arguments_and_support_an_empty_server()
    {
        await using var fixture = new RuntimeFixture();
        using (fixture.Scope.Enter())
        {
            using (new GameScope(Ioc.Resolve<object>("IoC.Scope.Create")).Enter())
            {
                RuntimeFixture.Register("Host.Administration", _ => throw new KeyNotFoundException());
                Assert.Throws<InvalidOperationException>(() => new RegisterIoCDependencyThreadRemoval().Execute());
            }
            new RegisterIoCDependencyGameTransfer().Execute();
            new RegisterIoCDependencyRebalancing().Execute();
        }
        Assert.Throws<ArgumentException>(() => fixture.Resolve<object>(GameDependencies.Queue, "extra"));
        Assert.Throws<ArgumentException>(() => fixture.Resolve<object>(ItemDependencies.Creator, "extra"));
        Assert.Throws<ArgumentException>(() => fixture.Resolve<object>(RuntimeDependencies.SnapshotAndStop));
        await fixture.Resolve<Task>(RebalanceDependencies.Rebalance).WaitAsync(TimeSpan.FromSeconds(10));
        var snapshots = await fixture.Resolve<Task<IReadOnlyDictionary<string, string>>>(
            RuntimeDependencies.SnapshotAndStop, new MemorySnapshotStore(new())).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Empty(snapshots);
        Assert.False(fixture.Runtime.Server.IsRunning);
    }

    [Fact]
    public async Task Configured_step_rejects_bad_inputs_and_uses_defaults_until_overridden()
    {
        await using var runtime = new RuntimeFixture();
        using var scope = runtime.Scope.Enter();
        var values = new Dictionary<string, JsonElement>();
        Ioc.Resolve<App.ICommand>("IoC.Register", "GameRules.ParameterValues",
            (Func<object[], object>)(_ => values)).Execute();
        var factory = new Mock<IConfiguredRuleCommandFactory<string, int>>();
        var command = new EmptyCommand();
        factory.Setup(f => f.Create("target", It.IsAny<int>())).Returns(command);
        var step = RegisterIoCDependencyRuleCommand.For<string, string, int>(
            "Speed", input => input, factory.Object, value => value.GetInt32(), 3);
        step.Execute();
        var create = Ioc.Resolve<Func<object[], Command>>("GameRules.Steps.Speed.Factory");
        Assert.Throws<ArgumentException>(() => create([]));
        Assert.Throws<ArgumentException>(() => create([12]));
        Assert.Same(command, create(["target"]));
        values.Add(step.Parameter!.Name, JsonSerializer.SerializeToElement(5));
        Assert.Same(command, create(["target"]));
        factory.Verify(f => f.Create("target", 3), Times.Once);
        factory.Verify(f => f.Create("target", 5), Times.Once);
    }

    [Fact]
    public async Task Startup_skips_existing_games_and_starts_the_others_when_admission_is_optional()
    {
        var runtime = new Mock<IGameRuntime>();
        runtime.SetupGet(r => r.Server).Returns(Mock.Of<IServer>());
        runtime.SetupGet(r => r.Games).Returns([Mock.Of<IManagedGameHost>(g => g.Id == "existing")]);
        var options = new BattleOptions { World = { Games = ["existing", "new"] } };
        var application = new GameSession(runtime.Object, new MemorySnapshotStore(new()), options);
        Assert.Null(application.Denial("new"));
        await application.Start();
        runtime.Verify(r => r.Start("existing"), Times.Never);
        runtime.Verify(r => r.Start("new"), Times.Once);
    }

    [Fact]
    public void Runtime_Composition_Rejects_Missing_Required_Dependencies()
    {
        Assert.Throws<ArgumentNullException>("actions", () => RegisterIoCDependencyActionConfigurations.FromEntries(null!));
        Assert.Throws<ArgumentNullException>("input", () => GameObjectRuleSchema.Load("unused", null, null, null!));
        Assert.Throws<ArgumentNullException>("optionalProperties", () => new RegisterIoCDependencyGameSnapshot(null!));
        Assert.Throws<ArgumentNullException>("tracks", () => new RegisterIoCDependencyOrderReceipts(null, null!));
        Assert.Throws<ArgumentNullException>("prepare", () => new GameRulePreviewReader(null!));
        Assert.Throws<ArgumentNullException>("directory", () => new DirectoryActionConfigurationSource(null!));
        Assert.Throws<ArgumentNullException>("gate", () => new GameHostLifecycle(null!));
        ExtensionDependencyBranchTests.VerifyGuards("GameTickCommand",
            [(Func<Command>)(() => new EmptyCommand()), (Action)(() => { })], "compose", "completed");
        ExtensionDependencyBranchTests.VerifyGuards("GameActivationWithCleanup",
            [Mock.Of<IGameActivation>(), (Func<Task>)(() => Task.CompletedTask)], "activation", "cleanup");
        ExtensionDependencyBranchTests.VerifyGuards("RegisterIoCDependencyErrorPolicy",
            [new Dictionary<Type, (ErrorAction, int)>(), Mock.Of<ILog>(), (Func<IMessage, IErrorRecovery, IErrorRecovery>)((_, recovery) => recovery)], "decorate");
        ExtensionDependencyBranchTests.VerifyGuards("RegisterIoCDependencyServerRuntime",
            [new WorldOptions(), new GameTransferOptions(), new PlacementOptions(), Mock.Of<IGameIdAdmission>()], "admission");
        ExtensionDependencyBranchTests.VerifyGuards("RegisterIoCDependencyServerPolicies",
            [new AuthorizationOptions(), Mock.Of<ILog>(), (Func<IMessage, IErrorRecovery, IErrorRecovery>)((_, recovery) => recovery)], "recovery");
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
        var application = new GameSession(runtime.Object, store, new BattleOptions { Snapshots = { RestoreOnStart = true } });

        Assert.Same(failure, await Assert.ThrowsAsync<FormatException>(application.Start));

        server.Verify(value => value.Start(), Times.Once());
        server.Verify(value => value.SoftStop(), Times.Once());
    }
}
