using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Moq;
using SpaceBattle.Contracts;
using SpaceBattle.Lib;
using SpaceBattle.Modules;

namespace SpaceBattle.Tests;

public class ModuleBoundaryTests
{
    [Fact]
    public void Missing_capability_is_rejected_with_or_without_a_capability_provider()
    {
        var builder = new Mock<IDataGameBuilder>();
        Assert.Throws<InvalidOperationException>(() => builder.Object.Require<IMatchSchedules>());
        var empty = new Mock<IDataGameBuilder>();
        empty.As<IGameCapabilities>();
        Assert.Throws<InvalidOperationException>(() => empty.Object.Require<IMatchSchedules>());
        var schedules = new MatchSchedules();
        var catalog = new GameExportCatalog([schedules], []);
        Assert.Single(catalog.Bind(typeof(GameMechanic)));
        Assert.Null(new GameAssemblyPolicy(null).Resolve(new AssemblyName()));
    }

    [Fact]
    public void Xml_nil_is_not_a_state()
    {
        const string xml = """<string xmlns="http://schemas.microsoft.com/2003/10/Serialization/" xmlns:i="http://www.w3.org/2001/XMLSchema-instance" i:nil="true"/>""";
        Assert.Equal("Missing game data.", Assert.Throws<FormatException>(() => new XmlGameDataCodec().Read<string>(xml)).Message);
    }

    [Fact]
    public void Invalid_state_and_unauthorized_reads_leave_the_last_commit_intact()
    {
        Assert.Throws<FormatException>(() => new MatchState<string>(["a"], _ => null!));
        var state = new MatchState<string>(["a"], _ => "start");
        Assert.Throws<UnauthorizedAccessException>(() => state.For("b"));
        state.Commit("next", null);
        Assert.Throws<FormatException>(() => state.Restore(null!));
        Assert.Equal("next", state.For("a"));
        var undo = new Mock<ITransactionUndo>();
        Action? rollback = null;
        undo.Setup(value => value.Record(It.IsAny<Action>())).Callback<Action>(action => rollback = action);
        state.Commit("last", undo.Object);
        Assert.Equal("last", state.For("a"));
        rollback!();
        Assert.Equal("next", state.For("a"));
    }

    [Fact]
    public void Initialization_rejects_an_item_owner_outside_the_roster()
    {
        var target = new Mock<IGamePluginRegistration>();
        var scope = new Mock<IGamePluginServices>();
        scope.Setup(s => s.Resolve<IReadOnlyList<string>>(GamePluginDependencies.Participants)).Returns(["a"]);
        new GameModuleBuilder(target.Object).OwnedItem("ship", "1", _ => "other");
        var call = Assert.Single(target.Invocations, i => i.Method.Name == "RegisterInitialization");
        var initialize = Assert.IsType<Action<IGamePluginServices>>(call.Arguments[0]);
        Assert.Throws<UnauthorizedAccessException>(() => initialize(scope.Object));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Commands_require_exactly_one_authenticated_message(bool match)
    {
        var target = new Mock<IGamePluginRegistration>();
        var scope = new Mock<IGamePluginServices>();
        scope.Setup(s => s.Resolve<IReadOnlyList<string>>(GamePluginDependencies.Participants)).Returns(["a"]);
        scope.Setup(s => s.ExecuteAction(It.IsAny<Action>())).Callback<Action>(run => run());
        scope.Setup(s => s.Resolve<MatchState<string>>(It.IsAny<string>()))
            .Returns(new MatchState<string>(["a"], _ => "initial"));
        var builder = new GameModuleBuilder(target.Object);
        if (match) builder.Register("match", "move", Mock.Of<IMatchRules<string, string, string, string>>());
        else builder.State("sample", () => "initial").Command("move", (_, _, _) => { });
        var call = Assert.Single(target.Invocations, i => i.Method.Name == "RegisterCommand");
        var create = Assert.IsType<Func<IGamePluginServices, object[], ICommand>>(call.Arguments[1]);
        Assert.Throws<UnauthorizedAccessException>(() => create(scope.Object, null!));
        Assert.Throws<UnauthorizedAccessException>(() => create(scope.Object, []));
        Assert.Throws<UnauthorizedAccessException>(() => create(scope.Object, ["anonymous"]));
        var stranger = Mock.Of<IAuthenticatedMessage>(m => m.PlayerId == "b");
        Assert.Throws<UnauthorizedAccessException>(() => create(scope.Object, [stranger]).Execute());
        var message = new Mock<IAuthenticatedMessage>();
        message.SetupGet(m => m.PlayerId).Returns("a");
        message.SetupGet(m => m.Args).Returns(JsonSerializer.SerializeToElement<string?>(null));
        if (match) Assert.Throws<FormatException>(() => create(scope.Object, [message.Object]).Execute());
    }
}
