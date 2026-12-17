using App.Scopes;
using Moq;
using SpaceBattle.Lib;
using Ioc = App.Ioc;

namespace SpaceBattle.Tests;

public sealed class GameWorldContractTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Theory]
    [InlineData("standard")]
    [InlineData("legacy")]
    [InlineData("plain")]
    public async Task Start_Restore_And_Transfer_Use_The_Receiving_Profile(string mode)
    {
        var first = new Profile(mode);
        var second = new Profile(mode);
        var third = new Profile(mode);
        var source = first.CreateServer();
        var restored = second.CreateServer();
        var target = third.CreateServer();
        try
        {
            await source.Start().WaitAsync(Timeout);
            var host = source.Runtime.Start("board");
            using (host.Game.Scope.Enter())
            {
                var world = Ioc.Resolve<IGameWorld>(GameWorldDependencies.Context);
                var old = Ioc.Resolve<IBattleContext>(BattleContextDependencies.Context);
                Assert.Same(world.Storage, old.Storage);
                world.Storage.Add("mark", new GameItem(new Dictionary<string, object>
                {
                    ["Id"] = "mark", ["Kind"] = "Marker", ["Value"] = 17
                }));
            }
            Assert.Equal(17, first.Value);
            await source.Runtime.SnapshotAndStop(source.Store).WaitAsync(Timeout);
            await restored.Start().WaitAsync(Timeout);
            await restored.Runtime.Restore(source.Store).WaitAsync(Timeout);
            await Assert.Single(restored.Runtime.Games).Enqueue(() => { }).WaitAsync(Timeout);
            Assert.Equal(17, second.Value);
            second.Storage.Get("mark").SetProperty("Value", 19);
            await target.Start().WaitAsync(Timeout);
            await restored.Runtime.Transfer("board", target.Runtime).WaitAsync(Timeout);
            await Assert.Single(target.Runtime.Games).Enqueue(() => { }).WaitAsync(Timeout);
            Assert.Equal(19, third.Value);
            Assert.Equal(17, first.Value);
            Assert.NotSame(second.Storage, third.Storage);
        }
        finally { await Task.WhenAll(source.Stop(), restored.Stop(), target.Stop()).WaitAsync(Timeout); }
    }

    [Theory]
    [InlineData("standard")]
    [InlineData("legacy")]
    [InlineData("plain")]
    public async Task Factory_Failure_Never_Publishes_A_Game_And_Transfer_Can_Retry(string mode)
    {
        var source = new Profile(mode).CreateServer();
        var failed = new Profile(mode) { Fail = true };
        var target = failed.CreateServer();
        try
        {
            await source.Start().WaitAsync(Timeout);
            await target.Start().WaitAsync(Timeout);
            var original = source.Runtime.Start("board");
            Assert.Throws<IOException>(() => target.Runtime.Start("board"));
            var snapshot = await original.PauseAndSnapshot().WaitAsync(Timeout);
            await original.Resume().WaitAsync(Timeout);
            target.Store.Save("board", snapshot);
            await Assert.ThrowsAsync<IOException>(() => target.Runtime.Restore(target.Store).WaitAsync(Timeout));
            await Assert.ThrowsAsync<IOException>(() => source.Runtime.Transfer("board", target.Runtime).WaitAsync(Timeout));
            Assert.Empty(target.Runtime.Games);
            Assert.Equal(GameHostState.Running, original.State);
            failed.Fail = false;
            await source.Runtime.Transfer("board", target.Runtime).WaitAsync(Timeout);
            Assert.Equal("board", Assert.Single(target.Runtime.Games).Id);
        }
        finally { await Task.WhenAll(source.Stop(), target.Stop()).WaitAsync(Timeout); }
    }

    private sealed record PlainWorld(string Id, IGameItemStorage Storage) : IGameWorld;

    [Fact]
    public async Task Invalid_World_Is_Rejected_Before_The_Host_Is_Published()
    {
        var server = new Profile("wrong-id").CreateServer();
        await server.Start().WaitAsync(Timeout);
        try
        {
            Assert.Throws<InvalidOperationException>(() => server.Runtime.Start("board"));
            Assert.Empty(server.Runtime.Games);
        }
        finally { await server.Stop().WaitAsync(Timeout); }
    }

    private sealed class Profile(string mode) : IServerExtension, IGameWorldFactory, IBattleContextFactory
    {
        private readonly List<IGameWorld> _created = [];
        public bool Fail { get; set; }
        public IGameItemStorage Storage => Assert.Single(_created).Storage;
        public object Value => Storage.Get("mark").GetProperty("Value");
        public ServerApplication CreateServer() => ServerComposition.Create(new ServerOptions
        {
            Threads = { ThreadCount = 1 },
            World = { ItemKinds = new() { ["Marker"] = ["Value"] } }
        }, new MemorySnapshotStore(new()), null, null, [this]);

        public void Configure(ServerExtensionRegistration registration)
        {
            registration.UseTokenValidator(Mock.Of<IPlayerTokenValidator>());
            if (mode == "legacy") registration.UseBattleContextFactory(this);
            else registration.UseGameWorldFactory(this);
        }

        IBattleContext IBattleContextFactory.Create(string id) => Track(new BattleContextFactory().Create(id));
        public IGameWorld Create(string id) => mode switch
        {
            "plain" => Track(new PlainWorld(id, new GameItemStorage())),
            "wrong-id" => new PlainWorld("other", new GameItemStorage()),
            _ => Track(new GameWorldFactory().Create(id))
        };

        private T Track<T>(T world) where T : IGameWorld
        {
            if (Fail) throw new IOException("World unavailable.");
            _created.Add(world);
            return world;
        }
    }

    [Fact]
    public void World_Factory_And_Legacy_Adapter_Expose_One_Storage_Per_Scope()
    {
        new InitCommand().Execute();
        using var root = new GameScope(Ioc.Resolve<object>("IoC.Scope.Create")).Enter();
        var factory = new Mock<IGameWorldFactory>(MockBehavior.Strict);
        var storage = new GameItemStorage();
        var world = Mock.Of<IGameWorld>(w => w.Id == "board" && w.Storage == storage);
        factory.Setup(f => f.Create("board")).Returns(world);
        new RegisterIoCDependencyGameWorldFactory(factory.Object).Execute();
        Assert.Same(factory.Object, Ioc.Resolve<IGameWorldFactory>(GameWorldDependencies.Factory));
        var oldFactory = Ioc.Resolve<IBattleContextFactory>(BattleContextDependencies.Factory);
        Assert.Same(storage, oldFactory.Create("board").Storage);
        new RegisterIoCDependencyGameWorld(world).Execute();
        var legacy = Ioc.Resolve<IBattleContext>(BattleContextDependencies.Context);
        Assert.Same(storage, legacy.Storage);
        Assert.Same(storage, Ioc.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage));
        Assert.Same(world, Ioc.Resolve<IGameWorld>(GameWorldDependencies.Context));
        using (new GameScope(Ioc.Resolve<object>("IoC.Scope.Create")).Enter())
        {
            var other = new GameWorldFactory().Create("counter");
            new RegisterIoCDependencyGameWorld(other).Execute();
            Assert.NotSame(storage, Ioc.Resolve<IBattleContext>(BattleContextDependencies.Context).Storage);
            Assert.Same(other, Ioc.Resolve<IGameWorld>(GameWorldDependencies.Context));
        }
        Assert.Same(legacy, Ioc.Resolve<IBattleContext>(BattleContextDependencies.Context));
        factory.Verify(f => f.Create("board"), Times.Once);
    }

    [Fact]
    public void Invalid_World_Contracts_Are_Rejected_Before_Registration()
    {
        Assert.Throws<ArgumentNullException>(() => new RegisterIoCDependencyGameWorld(null!));
        Assert.Throws<ArgumentNullException>(() => new RegisterIoCDependencyGameWorldFactory(null!));
        Assert.Throws<ArgumentNullException>(() => new GameWorld("game", null!));
        Assert.Throws<ArgumentException>(() => new GameWorld(" ", new GameItemStorage()));
    }
}
