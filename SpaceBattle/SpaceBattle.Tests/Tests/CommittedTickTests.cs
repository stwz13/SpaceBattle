using App;
using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class CommittedTickTests
{
    [Fact]
    public async Task Failed_Listener_Does_Not_Block_The_Next()
    {
        await using var fixture = new RuntimeFixture(1);
        using (fixture.Scope.Enter()) new RegisterIoCDependencyMacroCommand().Execute();

        var broken = new Mock<ICommittedTickListener>();
        broken.Setup(x => x.OnCommittedTick()).Throws<InvalidOperationException>();
        var recorder = new Mock<ICommittedTickListener>();
        var plugin = GamePluginPackage.Prepare("listen", [new GameMechanic(r =>
        {
            r.RegisterService(GamePluginService<ICommittedTickListener>.Declare("Plugins.Listener.Broken"), _ => broken.Object);
            r.RegisterService(GamePluginService<ICommittedTickListener>.Declare("Plugins.Listener.Recorder"), _ => recorder.Object);
        })]);
        var game = fixture.Runtime.Start("game");
        await game.Enqueue(() =>
        {
            RegisterIoCDependencyGamePlugins.Activate(plugin);

            var completed = Ioc.Resolve<Action>("GamePlugins.TickCompleted");
            completed();
            broken.Verify(x => x.OnCommittedTick(), Times.Once);
            recorder.Verify(x => x.OnCommittedTick(), Times.Once);
        }).WaitAsync(TimeSpan.FromSeconds(10));
    }
}
