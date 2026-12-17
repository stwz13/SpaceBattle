using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleResultHttpTests
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task Tick_Uses_One_Ordered_Reaction_Or_The_Default_Hit(bool matches, bool fails)
    {
        await using var host = new Factory();
        using var a = Player(host, "p1");
        using var b = Player(host, "p2");
        await Start(a, b);
        await Ship(a, "s1", "p1", 0);
        await Ship(b, "s2", "p2", 3);
        await Game(host).Enqueue(() =>
        {
            Tick();
            var target = Items().Get("s2");
            var shot = AddProjectile(Items().Get("s1"), new Vector(0, 0));
            var calls = new List<string>();
            var first = new Mock<ICollisionReaction>();
            var next = new Mock<ICollisionReaction>();
            first.Setup(r => r.Select(shot, target)).Returns(matches ? new CallbackCommand(() =>
            {
                calls.Add("first");
                if (fails) throw new InvalidOperationException("selected");
            }) : null);
            next.Setup(r => r.Select(shot, target)).Returns(matches ? new CallbackCommand(() => calls.Add("second")) : null);
            RegisterIoCDependencyCollisionReactions.Register(() => [first.Object, next.Object]);
            var error = Record.Exception(Tick);
            Assert.Equal(fails, error is not null);
            Assert.Equal(matches ? ["first"] : Array.Empty<string>(), calls);
            first.Verify(r => r.Select(shot, target), Times.Once);
            next.Verify(r => r.Select(shot, target), matches ? Times.Never() : Times.Once());
            Assert.Equal(matches ? 10 : 9, target.GetProperty("Health"));
            Assert.Equal(fails, Items().GetSnapshot().Contains(shot));
        }).WaitAsync(Timeout);
    }

    [Fact]
    public async Task Retirement_Failure_Propagates_After_The_Committed_Action_Without_A_Second_Hit()
    {
        await using var fixture = new RuntimeFixture(1);
        using var scope = fixture.Scope.Enter();
        var services = new Mock<IGamePluginServices> { CallBase = true };
        var hits = 0;
        var retirements = 0;
        var command = RegisterIoCDependencyCollisionReactions.Contact(services.Object,
            Mock.Of<IGameItem>(), Mock.Of<IGameItem>(), () => new CallbackCommand(() => hits++), () =>
            {
                retirements++;
                throw new InvalidOperationException("retire");
            });
        Assert.Equal("retire", Assert.Throws<InvalidOperationException>(command.Execute).Message);
        Assert.Equal((1, 1), (hits, retirements));
    }
}
