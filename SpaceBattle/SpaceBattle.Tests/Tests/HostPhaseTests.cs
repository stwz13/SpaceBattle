using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class HostPhaseTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Terminal_Phases_Cannot_Resume_Local_Execution(bool moved)
    {
        IGameHostLifecycle life = new GameHostLifecycle(new object());
        life.Resume();
        Assert.Throws<InvalidOperationException>(life.MarkMoved);
        life.BeginMove();
        Assert.Throws<InvalidOperationException>(life.BeginMove);
        life.Resume();
        life.BeginMove();
        if (moved)
        {
            life.MarkMoved();
            life.MarkMoved();
        }
        else
        {
            life.Stop();
            life.Stop();
            Assert.Throws<InvalidOperationException>(life.MarkMoved);
        }
        Assert.Throws<InvalidOperationException>(life.Resume);
        Assert.Throws<InvalidOperationException>(life.BeginMove);
        Assert.Equal(moved ? GameHostState.Moved : GameHostState.Stopped, life.State);
    }
}
