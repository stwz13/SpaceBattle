using App.Scopes;
using Moq;
using SpaceBattle.Lib;
using Ioc = App.Ioc;

namespace SpaceBattle.Tests;

public sealed class GameWorldContractTests
{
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
