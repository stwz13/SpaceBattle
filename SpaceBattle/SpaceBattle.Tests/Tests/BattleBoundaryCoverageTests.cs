using App;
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
    public async Task Movement_Registrations_Require_Exactly_One_Game_Item()
    {
        await using var fixture = new RuntimeFixture(1);
        var host = fixture.Runtime.Start("demo");
        var movement = ExtensionDependencyBranchTests.CreateLib(typeof(MoveCommand).Assembly, "WorldMovement",
            [Array.Empty<WorldMovementRule>(), (Func<string, IGameItem, Command>)((_, _) => new CallbackCommand(() => { })),
                (Action<Action>)(run => run())]);
        var registration = Assert.IsAssignableFrom<Command>(
            ExtensionDependencyBranchTests.CreateLib(typeof(MoveCommand).Assembly, "RegisterIoCDependencyBattleMovementControls", [movement]));

        await host.Enqueue(() =>
        {
            registration.Execute();
            var ship = new GameItem(new Dictionary<string, object>());
            var operation = Ioc.Resolve<LongOperationCommands>(MovementDependencies.CreateOperation, ship);
            Assert.Same(operation.Start, Ioc.Resolve<Command>(MovementDependencies.Start, ship));
            Assert.Same(operation.Stop, Ioc.Resolve<Command>(MovementDependencies.Stop, ship));
            Assert.Throws<ArgumentException>(() => Ioc.Resolve<LongOperationCommands>(MovementDependencies.CreateOperation));
            Assert.Throws<ArgumentException>(() => Ioc.Resolve<LongOperationCommands>(MovementDependencies.CreateOperation, "not an item"));
            Assert.Throws<ArgumentException>(() => Ioc.Resolve<LongOperationCommands>(MovementDependencies.CreateOperation, ship, ship));
        }).WaitAsync(TimeSpan.FromSeconds(10));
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
