using Moq;
using SpaceBattle.Lib;
using SpaceBattle.Meteors;

namespace SpaceBattle.Tests;

public sealed class MeteorTrajectoryTests
{
    [Fact]
    public async Task Stationary_Trajectory_Replaces_Default_Only_In_Its_Scope()
    {
        await using var fixture = new RuntimeFixture(1);
        using var root = fixture.Scope.Enter();
        var item = Mock.Of<IGameItem>();
        Assert.Equal(5, MeteorTrajectoryRegistration.Resolve(true, 10).NextX(item, 3, 2, 0));
        using (new GameScope(App.Ioc.Resolve<object>("IoC.Scope.Create")).Enter())
        {
            var stationary = new Mock<IMeteorTrajectory>();
            stationary.Setup(s => s.NextX(item, 3, 2, 0)).Returns(3);
            MeteorTrajectoryRegistration.Register(() => stationary.Object);
            Assert.Equal(3, MeteorTrajectoryRegistration.Resolve(true, 10).NextX(item, 3, 2, 0));
        }
        Assert.Equal(5, MeteorTrajectoryRegistration.Resolve(true, 10).NextX(item, 3, 2, 0));
    }
}
