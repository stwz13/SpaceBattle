using Microsoft.Extensions.DependencyInjection;
using Moq;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleResultHttpTests
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public async Task Selected_Victory_Tracker_Receives_The_Saved_Progress(bool finished, bool failRestore)
    {
        const string package = "test-victory";
        var expected = new BattleProgress(true, finished, finished ? "p2" : null);
        var original = new Mock<IRestorableBattleProgressTracker>();
        var current = new BattleProgress(false, false, null);
        original.SetupGet(t => t.Current).Returns(() => current);
        original.Setup(t => t.Observe(It.IsAny<IEnumerable<IGameItem>>()))
            .Callback<IEnumerable<IGameItem>>(ships =>
            {
                if (ships.Count() == 2) current = expected;
            });

        await using var application = new Factory();
        await using var source = application.WithWebHostBuilder(builder => builder.WithTestPackage(package, registration =>
        {
            registration.RequireGameStart();
            registration.RegisterService(VictoryDependencies.Tracker, _ => original.Object);
        }));
        using var first = Player(source, "p1");
        using var second = Player(source, "p2");
        await Start(first, second, new { plugins = new[] { package } });
        await Ship(first, "one", "p1", 0);
        await Ship(second, "two", "p2", 100);
        await Eventually(async () => await Result(first) == expected);
        var store = new MemorySnapshotStore(new());
        await source.Services.GetRequiredService<IServerApplication>().Runtime.SnapshotAndStop(store).WaitAsync(Timeout);

        var restored = new Mock<IRestorableBattleProgressTracker>();
        var progress = new BattleProgress(false, false, null);
        restored.SetupGet(t => t.Current).Returns(() => progress);
        restored.Setup(t => t.Restore(It.IsAny<BattleProgress>())).Callback<BattleProgress>(value => progress = value);
        if (failRestore) restored.Setup(t => t.Restore(expected)).Throws(new FormatException("Invalid victory state."));
        await using var other = new Factory();
        await using var destination = other.WithWebHostBuilder(builder => builder.WithTestPackage(package, registration =>
        {
            registration.RequireGameStart();
            registration.RegisterService(VictoryDependencies.Tracker, _ => restored.Object);
        }));
        using var spectator = Player(destination, "p2");
        var runtime = destination.Services.GetRequiredService<IServerApplication>().Runtime;
        if (failRestore)
        {
            var error = await Assert.ThrowsAsync<FormatException>(() => runtime.Restore(store).WaitAsync(Timeout));
            Assert.Equal("Invalid victory state.", error.Message);
            Assert.DoesNotContain(runtime.Games, game => game.Id == GameId);
            return;
        }
        await runtime.Restore(store).WaitAsync(Timeout);
        restored.Verify(t => t.Restore(expected), Times.Once);
        Assert.Equal(expected, await Result(spectator));
        if (finished) restored.Verify(t => t.Observe(It.IsAny<IEnumerable<IGameItem>>()), Times.Never);
    }
}
