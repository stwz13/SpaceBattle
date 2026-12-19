using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SpaceBattle.Lib;
using SpaceBattle.Http;
using SpaceBattle.Plugins;

namespace SpaceBattle.Tests;

public sealed class AutomaticRoundBranchTests
{
    [Fact]
    public void Restore_rejects_an_explicit_null_program_dictionary()
    {
        var registration = new Mock<IGamePluginRegistration>();
        new AutomaticProgramBattleMechanic(_ => throw new NotSupportedException(), TimeProvider.System,
            TimeSpan.FromSeconds(1), (_, _) => { }, () => { }, Mock.Of<IOrderSourceFactory>(),
            Mock.Of<IProgramOrderMapper>()).Configure(registration.Object);
        var section = Assert.Single(registration.Invocations, call => call.Method.Name == "RegisterSnapshotSection");
        var restore = Assert.IsType<Action<IGamePluginServices, System.Text.Json.Nodes.JsonNode>>(section.Arguments[2]);
        var failure = Assert.Throws<FormatException>(() => restore(Mock.Of<IGamePluginServices>(), null!));
        Assert.Contains("Expected programs", failure.Message);
    }

    [Fact]
    public async Task Round_admission_defers_unhandled_games_and_checks_the_inbox_before_parsing()
    {
        await using var fixture = new RuntimeFixture();
        var server = Mock.Of<IServerApplication>(s => s.Runtime == fixture.Runtime);
        var admission = new RoundHttpAdmission(server, Mock.Of<IProgramOrderReader>(), new PlayerProgramLimits(100, 100, 5));
        var player = new PlayerIdentity("bot", "test", false);
        Assert.Null(admission.Receive(player, "invalid"));

        var host = fixture.Runtime.Start("test");
        Assert.Null(admission.Receive(player, "invalid"));
        var inbox = new ClosedInbox();
        using (host.Game.Scope.Enter())
            RuntimeFixture.Register(AutomaticProgramBattleMechanic.HumanOrders.Key, _ => inbox);
        Assert.Same(inbox, RoundHttpAdmission.FindOrders(host));
        var denied = Assert.IsAssignableFrom<IStatusCodeHttpResult>(admission.Receive(player, "invalid"));
        Assert.Equal(403, denied.StatusCode);
    }

    private sealed class ClosedInbox : IHumanRoundInbox
    {
        public bool IsHuman(string player) => false;
        public Guid? GetOpenRound(string player) => null;
        public bool Submit(string player, Guid roundId, ProgramOrder order) => false;
    }

    [Fact]
    public void Missing_order_does_not_invoke_mapping_or_interpretation()
    {
        var dispatcher = new RoundProgramOrderDispatcher(new Mock<IMessageInterpreter>(MockBehavior.Strict).Object,
            new Mock<IProgramOrderMapper>(MockBehavior.Strict).Object);
        Assert.False(dispatcher.Dispatch(new PlayerIdentity("p", "g", false), null));
    }

    [Fact]
    public void Explicit_cleanup_interval_takes_precedence_over_the_turn_interval()
    {
        var configuration = new ConfigurationManager
        {
            ["PlayerPrograms:Automatic:CleanupRetryInterval"] = "00:00:00",
            ["PlayerPrograms:Automatic:TurnInterval"] = "00:00:01"
        };
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new AutomaticProgramBattleHostModule().Configure(new ServiceCollection(), configuration));
    }

    [Fact]
    public async Task Game_without_rules_cannot_install_program_sources_or_start_automatic_battles()
    {
        await using var fixture = new RuntimeFixture();
        var game = fixture.Resolve<IManagedGame>(GameDependencies.Create, "empty");
        using var scope = game.Scope.Enter();
        var flag = JsonSerializer.SerializeToElement(true);
        var automatic = new AutomaticProgramBattleRule(Mock.Of<IPlayerProgramStore>());
        Assert.Throws<InvalidOperationException>(() => automatic.Install(flag));
        Assert.Throws<InvalidOperationException>(() => new ProgramSourcesRule(false).Install(flag));
        Assert.Throws<InvalidOperationException>(() => App.Ioc.Resolve<IManagedGameHost>(GamePluginDependencies.Host));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("/messages", false)]
    [InlineData("/messages", true)]
    [InlineData("/games/missing/program/run", true)]
    [InlineData("/messages", true, "legacy")]
    [InlineData("/messages", true, "manual")]
    public async Task Middleware_defers_to_the_next_handler_without_an_applicable_program_rule(
        string? path, bool authenticated, string game = "missing")
    {
        var runtime = new Mock<IGameRuntime>();
        await using var fixture = new RuntimeFixture();
        runtime.Setup(r => r.Find("missing")).Throws<KeyNotFoundException>();
        runtime.Setup(r => r.Find("legacy")).Returns(Mock.Of<IGameHost>());
        runtime.Setup(r => r.Find("manual")).Returns(() => fixture.Runtime.Start("manual"));
        var tokens = new Mock<IPlayerTokenValidator>();
        tokens.Setup(t => t.Validate("session")).ReturnsAsync(new PlayerIdentity("p", game, false));
        var services = new ServiceCollection();
        services.AddShared(new HttpGameServices(tokens.Object, _ => throw new InvalidOperationException(), (_, _) => Task.CompletedTask));
        services.AddShared(Mock.Of<IServerApplication>(s => s.Runtime == runtime.Object));
        using var provider = services.BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = provider };
        context.Request.Method = "POST";
        context.Request.Path = path;
        if (authenticated) context.Request.Headers.Authorization = "Bearer session";
        var presence = new AutomaticProgramBattlePresence();
        presence.MarkActivated();
        var calls = 0;
        var middleware = new AutomaticProgramBattleHttpAccess(_ =>
        {
            calls++;
            return Task.CompletedTask;
        });
        await middleware.InvokeAsync(context, new ConfigurationManager(), presence);
        Assert.Equal(1, calls);
        tokens.Verify(t => t.Validate("session"), authenticated ? Times.Once() : Times.Never());
    }

    [Fact]
    public void Session_factory_requires_all_order_processing_dependencies()
    {
        var deadline = Mock.Of<IProgramSessionLimits>();
        var game = Mock.Of<IPlayerProgramGame>();
        var limits = Mock.Of<IPlayerProgramLimits>();
        var reader = Mock.Of<IProgramOrderReader>();
        var store = Mock.Of<IPlayerProgramStore>();
        Assert.Throws<ArgumentNullException>("orders", () => new PlayerProgramService(store, [], game, limits, null!));
        Assert.Throws<ArgumentNullException>("sessions", () => new SessionProgramOrderFlow(store, null!, [], game, limits, reader));
        Assert.Throws<ArgumentNullException>("deadline", () => new ProgramOrderSessionFactory(null!, [], game, limits, reader));
        Assert.Throws<ArgumentNullException>("languages", () => new ProgramOrderSessionFactory(deadline, null!, game, limits, reader));
        Assert.Throws<ArgumentNullException>("game", () => new ProgramOrderSessionFactory(deadline, [], null!, limits, reader));
        Assert.Throws<ArgumentNullException>("limits", () => new ProgramOrderSessionFactory(deadline, [], game, null!, reader));
        Assert.Throws<ArgumentNullException>("reader", () => new ProgramOrderSessionFactory(deadline, [], game, limits, null!));
    }

    [Fact]
    public void Automatic_battles_require_two_players_and_an_enabled_rule()
    {
        Assert.Throws<ArgumentNullException>("uploads", () => new AutomaticProgramBattleRule(null!));
        Assert.Throws<ArgumentNullException>("next", () => new AutomaticProgramBattleHttpAccess(null!));
        var rule = new AutomaticProgramBattleRule(Mock.Of<IPlayerProgramStore>());
        var enabled = JsonSerializer.SerializeToElement(true);
        Assert.Throws<ArgumentException>(() => rule.ValidateRoster(enabled, ["solo"]));
        Assert.Throws<ArgumentException>(() => rule.ValidateRoster(enabled, ["a", "b", "c"]));
        Assert.False(AutomaticProgramBattleRule.IsEnabled(null));
        Assert.False(AutomaticProgramBattleRule.IsEnabled(new GameActionRules(new Dictionary<string, string[]>(),
            new Dictionary<string, JsonElement> { [AutomaticProgramBattleRule.Parameter] = JsonSerializer.SerializeToElement(false) })));
    }

    [Fact]
    public void Session_order_flow_requires_a_dispatcher_interpreter_and_error_reporting()
    {
        var orders = Mock.Of<IProgramOrderFlow>();
        var sessions = Mock.Of<IProgramSessionOwner>();
        var mapper = Mock.Of<IProgramOrderMapper>();
        var dispatch = new RoundProgramOrderDispatcher(Mock.Of<IMessageInterpreter>(), mapper);
        Action<string, Exception> report = (_, _) => { };
        Assert.Throws<ArgumentNullException>("interpreter", () => new RoundProgramOrderDispatcher(null!, mapper));
        Assert.Throws<ArgumentNullException>("orders", () => new SessionAutomaticProgramOrders(null!, dispatch, report));
        Assert.Throws<ArgumentNullException>("report", () => new SessionAutomaticProgramOrders(orders, dispatch, null!));
        Assert.Throws<ArgumentNullException>("sessions", () =>
            new SessionAutomaticProgramBattle(null!, null!, "game", TimeProvider.System, TimeSpan.Zero, report));
        Assert.Throws<ArgumentNullException>("clock", () =>
            new SessionAutomaticProgramBattle(null!, sessions, "game", null!, TimeSpan.Zero, report));
        Assert.Throws<ArgumentNullException>("report", () =>
            new SessionAutomaticProgramBattle(null!, sessions, "game", TimeProvider.System, TimeSpan.Zero, null!));
        Assert.Throws<ArgumentNullException>("battle", () =>
            new SessionAutomaticProgramBattle(null!, sessions, "game", TimeProvider.System, TimeSpan.Zero, report));
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("{\"p1\":false,\"p2\":\"bot\"}")]
    [InlineData("{\"p1\":\"other\",\"p2\":\"bot\"}")]
    [InlineData("{\"p1\":\"bot\",\"p1\":\"human\"}")]
    [InlineData("{\"p1\":\"bot\"}")]
    [InlineData("{\"p1\":\"human\",\"p2\":\"human\"}")]
    public void Program_Sources_Reject_Malformed_Or_Incomplete_Assignments(string json)
    {
        using var document = JsonDocument.Parse(json);
        Assert.Throws<ArgumentException>(() => new ProgramSourcesRule(false).Validate(document.RootElement));
    }

    [Fact]
    public void Program_Sources_Enforce_Mode_And_Roster()
    {
        using var document = JsonDocument.Parse("""{"p1":"human","p2":"bot"}""");
        var mixed = new ProgramSourcesRule(false);
        var botOnly = new ProgramSourcesRule(true);

        mixed.Validate(document.RootElement);
        mixed.ValidateRoster(document.RootElement, ["p2", "p1"]);
        Assert.Throws<ArgumentException>(() => mixed.ValidateRoster(document.RootElement, ["p1", "other"]));
        Assert.Throws<ArgumentException>(() => botOnly.Validate(document.RootElement));
        Assert.Empty(ProgramSourcesRule.Humans(null));
        Assert.Empty(ProgramSourcesRule.Humans(new GameActionRules(new Dictionary<string, string[]>())));
        var rules = new GameActionRules(new Dictionary<string, string[]>(),
            new Dictionary<string, JsonElement> { [ProgramSourcesRule.Parameter] = document.RootElement });
        Assert.Equal("p1", Assert.Single(ProgramSourcesRule.Humans(rules)));
        using var allBots = JsonDocument.Parse("""{"p1":"bot","p2":"bot"}""");
        botOnly.Validate(allBots.RootElement);
    }

    [Fact]
    public async Task Round_Orders_Validate_The_Round_Player_And_Submission_Status()
    {
        var orders = new HumanRoundOrders(["human"]);
        var order = new ProgramOrder("ship", "move", null);

        Assert.Null(orders.GetOpenRound("human"));
        Assert.False(orders.Submit("human", Guid.Empty, order));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => orders.Read("human", CancellationToken.None));

        orders.Open();
        var round = Assert.IsType<Guid>(orders.GetOpenRound("human"));
        Assert.Null(orders.GetOpenRound("bot"));
        Assert.False(orders.Submit("human", Guid.Empty, order));
        Assert.False(orders.Submit("bot", round, order));
        Assert.True(orders.Submit("human", round, order));
        Assert.False(orders.Submit("human", round, order));
        Assert.Null(orders.GetOpenRound("human"));
        Assert.Same(order, await orders.Read("human", CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5)));

        orders.Close();
        Assert.Null(orders.GetOpenRound("human"));
    }

    [Fact]
    public void Battle_Rejects_Missing_Dependencies_And_Frozen_Programs()
    {
        var store = Mock.Of<IPlayerProgramStore>();
        var handlers = Mock.Of<IProgramOrderFlow>();
        var rounds = Mock.Of<IBattleRoundControl>();
        var human = new HumanRoundOrders([]);
        var source = Mock.Of<IOrderSource>();
        var factory = Mock.Of<IOrderSourceFactory>(value => value.Create(It.IsAny<string>(), It.IsAny<IProgramOrderFlow>()) == source);
        Action<string, Exception> report = (_, _) => { };

        Assert.Throws<ArgumentNullException>("participants", () => new AutomaticProgramBattle("game", null!, store, handlers, report, rounds, human, factory));
        Assert.Throws<ArgumentNullException>("store", () => new AutomaticProgramBattle("game", [], null!, handlers, report, rounds, human, factory));
        Assert.Throws<ArgumentNullException>("programs", () => new AutomaticProgramBattle("game", [], store, null!, report, rounds, human, factory));
        Assert.Throws<ArgumentNullException>("report", () => new AutomaticProgramBattle("game", [], store, handlers, null!, rounds, human, factory));
        Assert.Throws<ArgumentNullException>("rounds", () => new AutomaticProgramBattle("game", [], store, handlers, report, null!, human, factory));
        Assert.Throws<ArgumentNullException>("automatic", () => new RoundOrderSources(human, null!));

        var battle = new AutomaticProgramBattle("game", ["bot"], store, handlers, report, rounds, human, factory);
        Assert.Throws<InvalidOperationException>(battle.Activate);
    }

    [Fact]
    public async Task Tick_Releases_Only_A_Completed_Round_And_Dispatches_Its_Order_Once()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var order = new ProgramOrder("ship", "move", null);
        var pending = new TaskCompletionSource<ProgramOrder?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var store = new Mock<IPlayerProgramStore>();
        store.Setup(value => value.Find("bot")).Returns(new PlayerProgram("test", "source"));
        var source = new Mock<IOrderSource>();
        source.Setup(value => value.Read(It.IsAny<PlayerIdentity>(), It.IsAny<CancellationToken>()))
            .Returns((PlayerIdentity _, CancellationToken token) => pending.Task.WaitAsync(token));
        var factory = Mock.Of<IOrderSourceFactory>(value => value.Create(It.IsAny<string>(), It.IsAny<IProgramOrderFlow>()) == source.Object);
        var rounds = new Mock<IBattleRoundControl>();
        var handlers = new Mock<IProgramOrderFlow>();
        var human = new HumanRoundOrders([]);
        var released = false;
        rounds.Setup(value => value.Release()).Callback(() => released = true);
        var battle = new AutomaticProgramBattle("game", ["bot"], store.Object,
            handlers.Object, (_, error) => throw new InvalidOperationException("Unexpected order error.", error),
            rounds.Object, human, factory);

        battle.Activate();
        try
        {
            battle.Tick();
            battle.Tick();
            rounds.Verify(value => value.Release(), Times.Never);
            pending.SetResult(order);
            while (!released)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(10), timeout.Token);
                battle.Tick();
            }

            rounds.Verify(value => value.Release(), Times.Once);
            handlers.Verify(value => value.Dispatch(It.Is<PlayerIdentity>(player => player.PlayerId == "bot"), order), Times.Once);
        }
        finally
        {
            battle.Suspend();
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Unsuccessful_round_closes_intake_without_dispatching_orders(bool cancelled)
    {
        var store = Mock.Of<IPlayerProgramStore>(s => s.Find("bot") == new PlayerProgram("test", "source"));
        var source = new Mock<IOrderSource>();
        var failure = new IOException("order source unavailable");
        var result = cancelled ? Task.FromCanceled<ProgramOrder?>(new CancellationToken(true))
            : Task.FromException<ProgramOrder?>(failure);
        source.Setup(s => s.Read(It.IsAny<PlayerIdentity>(), It.IsAny<CancellationToken>())).Returns(result);
        var factory = Mock.Of<IOrderSourceFactory>(f => f.Create(It.IsAny<string>(), It.IsAny<IProgramOrderFlow>()) == source.Object);
        var rounds = new Mock<IBattleRoundControl>();
        var flow = new Mock<IProgramOrderFlow>();
        var errors = new List<Exception>();
        var released = false;
        rounds.Setup(r => r.Release()).Callback(() => released = true);
        var battle = new AutomaticProgramBattle("game", ["bot"], store, flow.Object, (_, error) => errors.Add(error),
            rounds.Object, new HumanRoundOrders([]), factory);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        battle.Activate();
        try
        {
            while (!released)
            {
                battle.Tick();
                await Task.Delay(10, timeout.Token);
            }
            if (cancelled) Assert.Empty(errors);
            else Assert.Same(failure, Assert.Single(errors).GetBaseException());
            flow.Verify(f => f.Dispatch(It.IsAny<PlayerIdentity>(), It.IsAny<ProgramOrder>()), Times.Never);
            rounds.Verify(r => r.Release(), Times.Once);
        }
        finally { battle.Suspend(); }
    }
}
