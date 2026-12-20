using System.Text.Json.Nodes;
using Moq;
using SpaceBattle.Lib;
using SpaceBattle.Plugins;

namespace SpaceBattle.Tests;

public sealed class BattlePluginBranchTests
{
    [Fact]
    public void Battle_Observation_Skips_Items_Without_Identity_And_Projects_Optional_Properties()
    {
        var unidentified = new TestGameItem();
        var unknownKind = new TestGameItem();
        unknownKind.SetProperty("Id", "unknown");
        var ship = Ship();
        var storage = new Mock<IGameItemStorage>();
        storage.Setup(value => value.GetSnapshot()).Returns(new IGameItem[] { unidentified, unknownKind, ship });

        var observed = Assert.Single(BattlePresentation.State(storage.Object, null).Items);
        Assert.Equal("ship", observed.Id);
        Assert.Equal("Ship", observed.Kind);
        Assert.Null(observed.Position);
        Assert.Null(observed.Direction);

        var access = Mock.Of<IAuthorizationPolicy>(value =>
            value.IsAllowed("player", FleetPermissions.ReadShipState, ship) == true);
        var projection = new ProgramShipProjection(new BattleShipKindClassifier(["Ship"]));
        var projected = Assert.Single(projection.Read(new PlayerIdentity("player", "game", false), storage.Object, access));
        Assert.Equal("ship", projected.Id);
        Assert.Null(projected.Position);
        Assert.Null(projected.Direction);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("{\"missile\":null}")]
    [InlineData("{\"missile\":\"1\"}")]
    [InlineData("{\"missile\":-1}")]
    public void Battle_Limits_Reject_A_Malformed_Projectile_Round_Snapshot(string json)
    {
        var schema = Assert.Single(new BattleLimitsPlugin().Profile.Sections);
        Assert.Throws<FormatException>(() => schema.Read(2, JsonNode.Parse(json)!));
    }

    [Fact]
    public void Round_Timing_Rejects_A_Negative_Stored_Round()
    {
        var timing = new RoundBattleTiming(Mock.Of<IProjectileLifecycle>(), new BattleLimits(10, 2), Mock.Of<IBattleRounds>());
        Assert.Throws<FormatException>(() => timing.Restore(JsonNode.Parse("""{"missile":-1}""")!));
    }

    [Fact]
    public void Null_Dependencies_Are_Rejected_When_Battle_Services_Are_Created()
    {
        Assert.Throws<ArgumentNullException>("time", () => new BattleClockModule(null!));
        Assert.Throws<ArgumentNullException>("clock", () => new BattleRulesPlugin(null!));
        Assert.Throws<ArgumentNullException>("tracker", () => new RuleDrivenBattleProgress(null!));
        Assert.Throws<ArgumentNullException>("progress", () => new BattleProgressTracker(["p1", "p2"], null).Restore(null!));
        Assert.Throws<ArgumentNullException>("read", () => new ProgramOrderSource(null!));
        Assert.Throws<ArgumentNullException>("interpreter", () =>
            new RoundProgramOrderDispatcher(null!, Mock.Of<IProgramOrderMapper>()));
    }

    [Fact]
    public void Battle_Archive_Requires_A_Path_Distinct_From_The_Snapshot_Store()
    {
        var snapshot = Path.Combine(Path.GetTempPath(), "game-snapshots");
        Assert.Null(BattleArchiveConfiguration.Open(snapshot, ""));
        Assert.Throws<ArgumentException>(() => BattleArchiveConfiguration.Open(snapshot, Path.Combine(snapshot, ".")));
    }

    private static TestGameItem Ship()
    {
        var ship = new TestGameItem();
        ship.SetProperty("Id", "ship");
        ship.SetProperty("Kind", "Ship");
        return ship;
    }
}
