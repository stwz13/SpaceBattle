using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class HostPhaseTests
{
    [Fact]
    public void Transitions_change_permissions_without_changing_another_game()
    {
        var life = new GameHostLifecycle(new object());
        var other = new GameHostLifecycle(new object());
        Assert.True(life.State.CanExecute);
        Assert.True(life.State.CanBeginMove);
        Assert.True(life.State.HasLocalOwner);
        Assert.False(life.State.TransferPending);
        Assert.False(life.State.ForwardsMessages);
        life.BeginMove();
        Assert.False(life.State.CanExecute);
        Assert.False(life.State.CanBeginMove);
        Assert.True(life.State.HasLocalOwner);
        Assert.True(life.State.TransferPending);
        Assert.True(other.State.CanExecute);
        life.MarkMoved();
        Assert.True(life.State.ForwardsMessages);
        Assert.False(life.State.HasLocalOwner);
        Assert.False(life.State.TransferPending);
        life.Stop();
        Assert.False(life.State.ForwardsMessages);
        Assert.False(life.State.CanExecute);
        Assert.False(life.State.HasLocalOwner);
        Assert.False(life.State.CanBeginMove);
    }

    [Fact]
    public void A_custom_phase_owns_its_transition_even_when_its_name_matches_a_builtin_phase()
    {
        var phase = new Moq.Mock<IHostPhase>();
        phase.SetupGet(p => p.Name).Returns("Stopped");
        phase.Setup(p => p.Resume()).Returns(RunningHostPhase.Instance);
        var life = new GameHostLifecycle(new object(), phase.Object);

        life.Resume();

        Assert.True(life.State.CanExecute);
        Assert.Throws<ArgumentNullException>(() => new GameHostLifecycle(new object(), null!));
    }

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
        Assert.Equal(moved ? MovedHostPhase.Instance : StoppedHostPhase.Instance, life.State);
    }
}
