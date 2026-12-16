using SpaceBattle.Lib;
using SpaceBattle.Plugins;

namespace SpaceBattle.Tests;

public sealed class BattleClockLifecycleTests
{
    [Fact]
    public void Pauses_And_Rejected_Resumes_Do_Not_Advance_Restored_Time()
    {
        var time = new Moq.Mock<TimeProvider>();
        long now = 0;
        time.SetupGet(t => t.TimestampFrequency).Returns(1L);
        time.Setup(t => t.GetTimestamp()).Returns(() => now);
        var clock = new BattleClock(time.Object, TimeSpan.Zero);
        clock.Restore(TimeSpan.FromSeconds(7));
        var allowed = false;
        IGameMechanicLifecycle lifecycle = new BattleClockLifecycle(clock, () => allowed);
        lifecycle.Activate();
        now = 5;
        Assert.Equal(TimeSpan.FromSeconds(7), clock.Elapsed);
        allowed = true;
        lifecycle.Activate();
        now = 8;
        lifecycle.Suspend();
        now = 20;
        Assert.Equal(TimeSpan.FromSeconds(10), clock.Elapsed);
        lifecycle.Activate();
        now = 21;
        Assert.Equal(TimeSpan.FromSeconds(11), clock.Elapsed);
    }
}
