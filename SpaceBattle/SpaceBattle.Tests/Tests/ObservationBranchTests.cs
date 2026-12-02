using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class ObservationBranchTests
{
    private const string Game = "observed";
    private static readonly BattleOutcome Archived = new(true, true, "winner");

    [Fact]
    public async Task A_Missing_Game_With_The_Archive_Disabled_Has_No_Observation()
    {
        var reader = new BattleObservationReader(Catalog(), null, UnexpectedProjection);
        Assert.Null(await reader.Read(Game, CancellationToken.None));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_Suspended_Host_Uses_The_Archive_Without_Invoking_Its_Thread(bool exists)
    {
        var host = new Mock<IManagedGameHost>();
        host.SetupGet(value => value.Id).Returns(Game);
        host.SetupGet(value => value.State).Returns(GameHostState.Moving);
        var reader = new BattleObservationReader(Catalog(host.Object), Archive(exists), UnexpectedProjection);
        if (exists)
        {
            var snapshot = Assert.IsType<BattleObservation>(await reader.Read(Game, CancellationToken.None));
            Assert.True(snapshot.Archived);
            Assert.Equal(Archived, snapshot.Progress);
        }
        else
            await Assert.ThrowsAsync<ServerOverloadedException>(() => reader.Read(Game, CancellationToken.None));
        host.Verify(value => value.Execute(It.IsAny<Action>()), Times.Never);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task A_Host_That_Changes_Before_Projection_Uses_The_Current_Archive(bool gameReplaced, bool exists)
    {
        var host = new Mock<IManagedGameHost>();
        host.SetupGet(value => value.Id).Returns(Game);
        var expected = Mock.Of<IManagedGame>();
        host.SetupSequence(value => value.Game).Returns(expected).Returns(gameReplaced ? Mock.Of<IManagedGame>() : expected);
        host.SetupSequence(value => value.State).Returns(GameHostState.Running)
            .Returns(gameReplaced ? GameHostState.Running : GameHostState.Moved);
        host.Setup(value => value.Execute(It.IsAny<Action>())).Returns((Action project) =>
        {
            project();
            return Task.CompletedTask;
        });

        var reader = new BattleObservationReader(Catalog(host.Object), Archive(exists), UnexpectedProjection);
        if (exists)
        {
            var snapshot = Assert.IsType<BattleObservation>(await reader.Read(Game, CancellationToken.None));
            Assert.Equal(Archived, snapshot.Progress);
            Assert.True(snapshot.Archived);
        }
        else
            await Assert.ThrowsAsync<ServerOverloadedException>(() => reader.Read(Game, CancellationToken.None));
        host.Verify(value => value.Execute(It.IsAny<Action>()), Times.Once);
    }

    private static BattleObservation UnexpectedProjection() => throw new InvalidOperationException("The active view is stale.");
    private static IGameCatalogView Catalog(params IManagedGameHost[] hosts) => Mock.Of<IGameCatalogView>(catalog => catalog.Games == hosts);
    private static IBattleResultReader Archive(bool exists) => Mock.Of<IBattleResultReader>(archive => archive.Find(Game) == (exists ? Archived : null));
}
