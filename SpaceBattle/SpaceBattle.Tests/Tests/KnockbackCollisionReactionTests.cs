using SpaceBattle.Lib;
using SpaceBattle.Plugins;

namespace SpaceBattle.Tests;

public sealed class KnockbackCollisionReactionTests
{
    [Theory]
    [InlineData(null, 2)]
    [InlineData(2, null)]
    [InlineData(1, 2)]
    public void Unsupported_Objects_Leave_The_Contact_To_The_Next_Reaction(int? velocityDimensions, int? positionDimensions)
    {
        var source = new GameItem(new Dictionary<string, object>());
        var target = new GameItem(new Dictionary<string, object>());
        if (velocityDimensions is int velocity)
            source.SetProperty(nameof(IMoving.Velocity), new Vector(new int[velocity]));
        if (positionDimensions is int position)
            target.SetProperty(nameof(IMoving.Position), new Vector(new int[position]));
        var reaction = new KnockbackCollisionReaction(
            () => throw new InvalidOperationException("No property is changed."),
            item => BattleItemProperties.Read<Vector>(item, nameof(IMoving.Velocity)));

        Assert.Null(reaction.Select(source, target));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Knockback_Leaves_A_Source_Without_A_Resolvable_Velocity_Unhandled(bool hasSpeed, bool hasDirection)
    {
        await using var fixture = new RuntimeFixture(threads: 1);
        using var scope = fixture.Scope.Enter();
        var source = new GameItem(new Dictionary<string, object>());
        if (hasSpeed) source.SetProperty("Speed", 3);
        if (hasDirection) source.SetProperty(nameof(IRotating.Direction), new Angle(0));

        Assert.Null(CollisionKnockbackPlugin.ReadVelocity(source));
    }

    [Fact]
    public void Knockback_Saturates_The_Grid_And_Selection_Does_Not_Move_The_Target()
    {
        var initial = new Vector(int.MinValue, 2);
        var source = new GameItem(new Dictionary<string, object> { [nameof(IMoving.Velocity)] = new Vector(-20, 2) });
        var target = new GameItem(new Dictionary<string, object> { [nameof(IMoving.Position)] = initial });
        var reaction = new KnockbackCollisionReaction(() => null, CollisionKnockbackPlugin.ReadVelocity);

        var command = reaction.Select(source, target);

        Assert.Equal(initial, target.GetProperty(nameof(IMoving.Position)));
        Assert.NotNull(command);
        command.Execute();
        Assert.Equal(new Vector(int.MinValue, 3), target.GetProperty(nameof(IMoving.Position)));
    }
}
