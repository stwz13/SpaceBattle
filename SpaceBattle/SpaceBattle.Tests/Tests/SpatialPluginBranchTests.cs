using System.Text.Json.Nodes;
using Moq;
using SpaceBattle.Lib;
using SpaceBattle.Meteors;

namespace SpaceBattle.Tests;

public sealed class SpatialPluginBranchTests
{
    [Theory]
    [InlineData("[]", false)]
    [InlineData("{}", false)]
    [InlineData("{\"NextRound\":null,\"SpawnIndex\":0}", false)]
    [InlineData("{\"NextRound\":\"1\",\"SpawnIndex\":0}", false)]
    [InlineData("{\"NextRound\":-1,\"SpawnIndex\":0}", false)]
    [InlineData("{\"NextRound\":1,\"Other\":0}", false)]
    [InlineData("{\"NextRound\":1,\"SpawnIndex\":1.5}", false)]
    [InlineData("{\"NextRound\":1,\"SpawnIndex\":-1}", false)]
    [InlineData("{\"NextRound\":0,\"SpawnIndex\":0}", true)]
    public void Meteor_Snapshot_Requires_Exactly_Two_Nonnegative_Integer_Fields(string json, bool valid) =>
        Assert.Equal(valid, MeteorFieldSnapshot.Valid(JsonNode.Parse(json)!));

    [Theory]
    [InlineData(-5, -1, true)]
    [InlineData(-4, -1, false)]
    [InlineData(5, 1, true)]
    [InlineData(4, 1, false)]
    public void Meteor_Exits_When_It_Reaches_The_Boundary_In_Its_Direction(int position, int velocity, bool exited)
    {
        var region = new MeteorRegion(-5, 5, 0, 1, 2);
        var motion = new MeteorMotion(region, (_, _) => { });
        var item = new TestGameItem();
        item.SetProperty("Position", new Vector(position, 0));
        item.SetProperty("Velocity", new Vector(velocity, 0));

        Assert.Equal(exited, motion.HasExited(item));
    }

    [Fact]
    public void Meteor_Field_Can_Save_Before_Activation_And_Schedules_On_Its_First_Tick()
    {
        var region = new MeteorRegion(-5, 5, 0, 1, 2);
        var rounds = new Mock<IBattleRounds>();
        rounds.SetupGet(value => value.Number).Returns(10);
        var field = new MeteorField(new MeteorSpawnPolicy(1, 2, region), new NoSpawnMeteorObjects(),
            new MeteorMotion(region, (_, _) => { }), Mock.Of<IBattleShipClassifier>(),
            Mock.Of<IProjectileCollisionDetector>(), new RoundMeteorSchedule(rounds.Object, 2))
            { Contact = (_, _) => throw new InvalidOperationException("There are no meteors in the frame.") };

        Assert.Equal(new MeteorFieldSnapshot(12, 0), field.Save());
        field.Prepare([]);
        Assert.Equal(new MeteorFieldSnapshot(12, 0), field.Save());
    }

    private sealed class NoSpawnMeteorObjects : IMeteorObjects
    {
        public void Spawn(long timestamp, long index) => throw new InvalidOperationException("Spawn is not due.");
        public void Remove(IGameItem item) => throw new InvalidOperationException("There are no meteors.");
    }

    [Fact]
    public void Collision_Frame_Rejects_Missing_Collections()
    {
        Assert.Throws<ArgumentNullException>("items", () => new WorldCollisionFrame(null!, new Dictionary<IGameItem, MovementSegment>()));
        Assert.Throws<ArgumentNullException>("segments", () => new WorldCollisionFrame([], null!));
    }

    [Fact]
    public void Tracked_Movement_Requires_Each_Part_Of_The_Write_Operation()
    {
        var write = Mock.Of<ICommand>();
        var position = new Vector(1, 2);
        Func<Vector> read = () => position;
        Action ensure = () => { };
        Action<MovementSegment> record = _ => { };

        Assert.Throws<ArgumentNullException>("write", () => new TrackMovementWriteCommand(null!, read, position, ensure, record));
        Assert.Throws<ArgumentNullException>("readPosition", () => new TrackMovementWriteCommand(write, null!, position, ensure, record));
        Assert.Throws<ArgumentNullException>("requested", () => new TrackMovementWriteCommand(write, read, null!, ensure, record));
        Assert.Throws<ArgumentNullException>("ensureCanMove", () => new TrackMovementWriteCommand(write, read, position, null!, record));
        Assert.Throws<ArgumentNullException>("record", () => new TrackMovementWriteCommand(write, read, position, ensure, null!));
    }
}
