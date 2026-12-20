using App;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public class GameRulesLobbyTests
{
    [Theory]
    [InlineData(" ", "Move")]
    [InlineData("Jump", " ")]
    [InlineData("Hit", null)]
    public void Rules_Reject_Blank_Action_Or_Step_Names(string action, string? step)
    {
        Assert.Throws<ArgumentException>(() => new GameActionRules(new Dictionary<string, string[]>
        {
            [action] = [step!]
        }));
    }

    [Fact]
    public void Rules_Reject_Empty_Lists_And_Keep_A_Copy_Of_Submitted_Steps()
    {
        var definitions = new Dictionary<string, string[]> { ["Movement"] = [] };
        Assert.Throws<ArgumentException>(() => new GameActionRules(definitions));
        definitions["Movement"] = ["Move", "BurnFuel"];
        var rules = new GameActionRules(definitions);
        definitions["Movement"][0] = "Shoot";
        definitions.Clear();
        Assert.Equal(new[] { "Move", "BurnFuel" }, rules.Actions["Movement"]);
    }

    [Fact]
    public void Lobby_Rejects_Invalid_Rosters_And_Nonparticipants()
    {
        Assert.Throws<ArgumentException>(() => new GameRulesLobby("game", []));
        Assert.Throws<ArgumentException>(() => new GameRulesLobby("game", ["p1", "p1"]));
        Assert.Throws<ArgumentException>(() => new GameRulesLobby("game", ["p1", " "]));
        var lobby = new GameRulesLobby("game", ["p1"]);
        Assert.Null(lobby.Current);
        Assert.Throws<InvalidOperationException>(() => lobby.Confirm("p1", 1));
        Assert.Throws<UnauthorizedAccessException>(() => lobby.Propose("p2", Movement("Move")));
        var revision = lobby.Propose("p1", Movement("Move"));
        Assert.Throws<UnauthorizedAccessException>(() => lobby.Confirm("p2", revision));
    }

    [Fact]
    public async Task Only_Unanimous_Current_Rules_Start_And_Affect_Their_Game()
    {
        const string move = "Plugins.Test.Move";
        var package = GamePluginPackage.Prepare("movement", [new GameMechanic(registration =>
        {
            registration.RegisterCommand(move, (_, args) => new CallbackCommand(() =>
            {
                var item = (IGameItem)args[0];
                item.SetProperty("Position", (Vector)item.GetProperty("Position") + new Vector(2, 1));
            }));
            registration.RegisterAction(new GamePluginAction("Movement", [move], [move]));
        })]);
        var library = new GameRuleLibrary(new Packages(package));
        AgreedGameStarter starter = null!;
        var app = JwtServerComposition.Create(new ServerOptions
        {
            World = { Games = ["default-game"] },
            ModuleSettings = new JwtOptions { Secret = AuthenticationTests.Secret }.AsSettings()
        }, configureCommands: () =>
        {
            new RegisterIoCDependencyMacroCommand().Execute();
            new RegisterIoCDependencyActionComposition().Execute();
            starter = GameRulesComposition.CreateStarter(GameRuleParameterCatalog.Empty, library.Prepare);
        });
        var lobby = new GameRulesLobby("custom-game", ["p1", "p2"])
        {
            ValidateConfiguration = rules => library.Prepare(rules)
        };
        GameActionRules Select(params string[] steps) => new(new Dictionary<string, string[]> { ["Movement"] = steps }, plugins: ["movement"]);
        var original = lobby.Propose("p1", Select(move));
        lobby.Confirm("p1", original);
        Assert.Throws<ArgumentException>(() => lobby.Propose("p2", Select("Plugins.Missing")));
        var updated = lobby.Propose("p2", Select(move, move));

        Assert.Empty(lobby.Current!.ConfirmedBy);
        Assert.Throws<InvalidOperationException>(() => lobby.Confirm("p1", original));
        Assert.Throws<InvalidOperationException>(() => starter.Start(lobby, "p1", original));
        lobby.Confirm("p1", updated);
        lobby.Confirm("p1", updated);
        Assert.Equal(new[] { "p1" }, lobby.Current.ConfirmedBy);
        Assert.Throws<InvalidOperationException>(() => starter.Start(lobby, "p1", updated));
        lobby.Confirm("p2", updated);
        Assert.Throws<UnauthorizedAccessException>(() => starter.Start(lobby, "other", updated));
        Assert.Throws<InvalidOperationException>(() => starter.Start(lobby, "p1", updated));
        Assert.False(lobby.Current.HasStarted);

        await app.Start();
        try
        {
            var started = await Task.WhenAll(Task.Run(() => starter.Start(lobby, "p1", updated)),
                Task.Run(() => starter.Start(lobby, "p2", updated))).WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Same(started[0], started[1]);
            Assert.True(lobby.Current.HasStarted);
            Assert.Throws<InvalidOperationException>(() => lobby.Propose("p1", Movement("Rotate")));
            Assert.Throws<InvalidOperationException>(() => lobby.Confirm("p2", updated));

            var custom = started[0];
            var standard = Assert.IsAssignableFrom<IManagedGameHost>(app.Runtime.Find("default-game"));
            await custom.Execute(() =>
            {
                var ship = new GameItem(new Dictionary<string, object> { ["Position"] = new Vector(0, 0) });
                Ioc.Resolve<global::Platform.Runtime.ICommand>("Commands.Action", "Movement", ship).Execute();
                Assert.Equal(new Vector(4, 2), ship.GetProperty("Position"));
            }).WaitAsync(TimeSpan.FromSeconds(10));
            await standard.Execute(() => Assert.False(ScopeExecution.TryResolve<global::Platform.Runtime.ICommand>(move, out _)))
                .WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally { await app.Stop().WaitAsync(TimeSpan.FromSeconds(10)); }
    }

    [Fact]
    public async Task Confirmed_Start_Without_Participant_Provider_Initializes_An_Empty_Roster()
    {
        var installation = new Moq.Mock<IGameRuleInstallation>();
        var library = new GameRuleLibrary(Moq.Mock.Of<IGamePluginCatalog>());
        AgreedGameStarter starter = null!;
        var app = JwtServerComposition.Create(new ServerOptions
        {
            World = { Games = ["default-game"] },
            ModuleSettings = new JwtOptions { Secret = AuthenticationTests.Secret }.AsSettings()
        }, configureCommands: () =>
        {
            new RegisterIoCDependencyMacroCommand().Execute();
            new RegisterIoCDependencyActionComposition().Execute();
            starter = GameRulesComposition.CreateStarter(installation.Object, library.Prepare);
        });
        var lobby = new ConfirmedStart();
        await app.Start();
        try
        {
            var host = starter.Start(lobby, "player", 1);
            Assert.Same(host, app.Runtime.Find(lobby.GameId));
            installation.Verify(service => service.Initialize(lobby.Rules.Parameters,
                Moq.It.Is<IReadOnlyList<string>>(players => players.Count == 0)), Moq.Times.Once);
        }
        finally { await app.Stop().WaitAsync(TimeSpan.FromSeconds(10)); }
    }

    private sealed class ConfirmedStart : IConfirmedGameStart
    {
        public string GameId => "without-roster";
        public GameActionRules Rules { get; } = new(new Dictionary<string, string[]>());
        public IManagedGameHost Start(string playerId, long revision, Func<GameActionRules, IManagedGameHost> start)
            => start(Rules);
    }

    private static GameActionRules Movement(params string[] steps) =>
        new(new Dictionary<string, string[]> { ["Movement"] = steps });

    private sealed class Packages(GamePluginPackage package) : IGamePluginCatalog
    {
        public IReadOnlyList<string> Names => [package.Name];
        public GamePluginPackage Load(string name) => name == package.Name ? package : throw new KeyNotFoundException(name);
    }
}
