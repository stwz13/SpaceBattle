using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class CollisionReactionTests
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void Retirement_Happens_Only_After_Success_And_Cannot_Replay_The_Hit(bool fail, bool cleanupFails)
    {
        var source = new TestGameItem();
        var target = new TestGameItem();
        source.SetProperty("Position", new Vector(2, 0));
        target.SetProperty("Position", new Vector(2, 0));
        var frame = new WorldCollisionFrame([source, target], new Dictionary<IGameItem, MovementSegment>
        {
            [source] = new(new Vector(0, 0), new Vector(2, 0))
        });
        var calls = new List<string>();
        var policy = new ContactPolicy(item => item == source, _ => true, (_, _) => true, _ => true,
            (_, _) => new CallbackCommand(() =>
            {
                calls.Add("hit");
                if (fail) throw new InvalidOperationException("impact");
            }), _ =>
            {
                calls.Add("retire");
                if (cleanupFails) throw new InvalidOperationException("cleanup");
            });
        var services = new Mock<IGamePluginServices> { CallBase = true };
        var command = new ProcessContacts(frame, new IndexedFrameCollisionDetector(new SegmentProjectileCollisionDetector()),
            services.Object, [policy], null);
        var error = Record.Exception(command.Execute);
        Assert.Equal(fail ? "impact" : cleanupFails ? "cleanup" : null, error?.Message);
        Assert.Equal(fail ? ["hit"] : new[] { "hit", "retire" }, calls);
    }
}
