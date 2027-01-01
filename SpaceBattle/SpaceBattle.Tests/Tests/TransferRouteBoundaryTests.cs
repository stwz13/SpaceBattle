using Moq;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public class TransferRouteBoundaryTests
{
    private static readonly PeerTransferOptions Options = new()
    {
        Peers = { ["one"] = "https://one.test", ["two"] = "https://two.test" }
    };

    private sealed class Routes : ITransferRouteStore
    {
        public Dictionary<string, TransferRoute> Saved { get; } = new();
        public IReadOnlyDictionary<string, TransferRoute> Load() => Saved;
        public void Save(string id, TransferRoute? route)
        {
            if (route is null) Saved.Remove(id);
            else Saved[id] = route;
        }
    }

    [Fact]
    public void Transfer_services_require_their_dependencies()
    {
        Assert.Throws<ArgumentNullException>(() => new ConfiguredTransferTargetCatalog(null!, _ => null));
        Assert.Throws<ArgumentNullException>(() => new ConfiguredTransferTargetCatalog(new Dictionary<string, IRemoteServer>(), null!));
        Assert.Throws<ArgumentNullException>(() => new OperatorTransferAccess(null!));
        Assert.Throws<ArgumentNullException>(() => new OperatorTransferEndpoints(null!));
    }

    [Fact]
    public void Route_journal_rejects_missing_document_and_incomplete_entries()
    {
        var path = Path.GetTempFileName();
        try
        {
            var store = new FileTransferRouteStore(new PeerTransferOptions { RoutesPath = path });
            File.WriteAllText(path, "null");
            Assert.Throws<InvalidDataException>(() => store.Load());
            foreach (var json in new[] { """{"game":null}""", """{" ":{"Destination":"one"}}""",
                         """{"game":{"Destination":"unknown"}}""" })
            {
                File.WriteAllText(path, json);
                Assert.Throws<InvalidDataException>(() => new GameTransferRoutes(Options, store));
            }
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task Only_original_destination_can_retry_an_interrupted_transfer()
    {
        var store = new Routes();
        var routes = new GameTransferRoutes(Options, store);
        var runtime = new Mock<IGameRuntime>();
        var app = Mock.Of<IBattleApplication>(s => s.Runtime == runtime.Object);
        var game = new Mock<IManagedGameHost>();
        game.SetupGet(g => g.State).Returns(MovingHostPhase.Instance);
        runtime.Setup(r => r.Find("game")).Returns(game.Object);
        var peers = Options.Peers.Keys.ToDictionary(key => key, _ => Mock.Of<IRemoteServer>());
        await routes.Transfer(app, peers, "game", "one");
        Assert.False(store.Saved["game"].Committed);
        await Assert.ThrowsAsync<TransferConflictException>(() => routes.Transfer(app, peers, "game", "two"));
        game.SetupGet(g => g.State).Returns(MovedHostPhase.Instance);
        await routes.Transfer(app, peers, "game", "one");
        Assert.Equal(new Uri("https://one.test"), await routes.Locate("game", default));
        Assert.True(store.Saved["game"].Committed);
        runtime.Verify(r => r.Transfer("game", peers["two"]), Times.Never);
    }

    [Fact]
    public async Task Missing_game_does_not_leave_a_reserved_id()
    {
        var store = new Routes();
        var routes = new GameTransferRoutes(Options, store);
        var runtime = new Mock<IGameRuntime>();
        var app = Mock.Of<IBattleApplication>(s => s.Runtime == runtime.Object);
        var peers = new Dictionary<string, IRemoteServer> { ["one"] = Mock.Of<IRemoteServer>() };
        runtime.Setup(r => r.Transfer("absent", peers["one"])).ThrowsAsync(new KeyNotFoundException());
        await Assert.ThrowsAsync<KeyNotFoundException>(() => routes.Transfer(app, peers, "absent", "one"));
        Assert.Null(routes.Denial("absent"));
        Assert.Empty(store.Saved);
    }
}
