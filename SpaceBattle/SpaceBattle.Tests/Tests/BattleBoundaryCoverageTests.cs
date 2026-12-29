using Moq;
using SpaceBattle.Lib;
using Command = Platform.Runtime.ICommand;

namespace SpaceBattle.Tests;

public sealed class BattleBoundaryCoverageTests
{
    [Theory]
    [InlineData(" ")]
    [InlineData("Actor")]
    public void Fleet_Order_Roles_Must_Be_Named_And_Distinct(string conflictingRole)
    {
        Assert.Throws<ArgumentException>("otherRoles", () => new FleetContextOrder("Refuel", "Actor", [conflictingRole]));
    }

    [Fact]
    public void Commands_Reject_Missing_Required_Participants_Before_Executing()
    {
        Assert.Throws<ArgumentNullException>("obj", () => new BurnFuelCommand(null!));
        Assert.Throws<ArgumentNullException>("obj", () => new CheckFuelCommand(null!));
        Assert.Throws<ArgumentNullException>("moving", () => new MoveCommand(null!));
        Assert.Throws<ArgumentNullException>("target", () => new RefuelCommand(null!, Mock.Of<IRefuelSource>()));
        Assert.Throws<ArgumentNullException>("source", () => new RefuelCommand(Mock.Of<IRefuelTarget>(), null!));
        Assert.Throws<ArgumentNullException>("index", () => new CollisionCommand((ICollisionIndex)null!, () => new Vector(0, 0), Mock.Of<Command>()));
        ExtensionDependencyBranchTests.VerifyGuards(typeof(StartingFleetPlanner).Assembly, "CreateStartingFleetsCommand",
            [Mock.Of<IItemCreator>(), Array.Empty<StartingFleetItem>()], "creator", "items");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Retiring_A_Previously_Removed_Projectile_Does_Not_Remove_A_Replacement(bool replaced)
    {
        var storage = new GameItemStorage();
        var projectile = new GameItem(new Dictionary<string, object>
        {
            ["Id"] = "same", ["Kind"] = "Projectile", ["Owner"] = "p", ["Destroyed"] = false
        });
        var replacement = new GameItem(new Dictionary<string, object> { ["Id"] = "same", ["Destroyed"] = false });
        if (replaced) storage.Add("same", replacement);
        var flights = new ProjectileLifetimeFactory(5).Create(storage);
        flights.RestoreAge(projectile, 4);

        flights.Retire(projectile);

        Assert.Equal(true, projectile.GetProperty("Destroyed"));
        Assert.Equal(0, flights.GetAge(projectile));
        if (replaced) Assert.Same(replacement, Assert.Single(storage.GetSnapshot()));
        else Assert.Empty(storage.GetSnapshot());
    }
}
