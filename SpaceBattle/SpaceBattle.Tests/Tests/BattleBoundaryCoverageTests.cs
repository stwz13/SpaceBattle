using App;
using Moq;
using SpaceBattle.Lib;
using Command = SpaceBattle.Lib.ICommand;

namespace SpaceBattle.Tests;

public sealed class BattleBoundaryCoverageTests
{
    [Fact]
    public async Task Observation_Omits_Objects_Without_Identity_Or_Kind()
    {
        await using var fixture = new RuntimeFixture(1);
        using (fixture.Scope.Enter())
        {
            new BattleSimulationModule(new BattleShipKindClassifier(["Ship"]), new SegmentProjectileCollisionDetector()).Configure();
            new RegisterIoCDependencyBattleObservation().Execute();
        }
        var host = fixture.Runtime.Start("demo");

        await host.Enqueue(() =>
        {
            var storage = Ioc.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage);
            storage.Add("no-id", new GameItem(new Dictionary<string, object> { ["Kind"] = "Ship" }));
            storage.Add("no-kind", new GameItem(new Dictionary<string, object> { ["Id"] = "no-kind" }));
            storage.Add("valid", new GameItem(new Dictionary<string, object> { ["Id"] = "valid", ["Kind"] = "Ship" }));

            var item = Assert.Single(RegisterIoCDependencyBattleObservation.ReadCurrent().Items);

            Assert.Equal("valid", item.Id);
            Assert.Equal("Ship", item.Kind);
            Assert.Null(item.Owner);
            Assert.Null(item.Position);
            Assert.Null(item.Direction);
        }).WaitAsync(TimeSpan.FromSeconds(10));
    }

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
    public void Battle_Phases_And_Tracked_Movement_Require_Their_Declared_Dependencies()
    {
        var movement = ExtensionDependencyBranchTests.CreateLib(typeof(MoveCommand).Assembly, "WorldMovement",
            [Array.Empty<WorldMovementRule>(), (Func<string, IGameItem, Command>)((_, _) => new CallbackCommand(() => { })),
                (Action<Action>)(run => run())]);
        ExtensionDependencyBranchTests.VerifyGuards(typeof(BattleSimulationModule).Assembly, "BattleTickPhases",
            [Mock.Of<IBattleExecutionProgress>(), ExtensionDependencyBranchTests.CreateLib(typeof(BattleShipKindClassifier).Assembly, "BattleOutcomeRule",
                [Mock.Of<IBattleExecutionProgress>(), Mock.Of<IBattleShipClassifier>(), (Action)(() => { }), (Action)(() => { })]),
                movement, (Func<Func<IGameItem, bool>>)(() => _ => false),
                Mock.Of<IProjectileLifecycle>(), (Action<IReadOnlyCollection<IGameItem>>)(_ => { }), (Action<IReadOnlyCollection<IGameItem>>)(_ => { })],
            "progress", "outcome", "movement", "hasRecordedMovement", "projectiles", "prepare", "complete");
        var position = new Vector(7, 9);
        ExtensionDependencyBranchTests.VerifyGuards("TrackMovementWriteCommand",
            [new CallbackCommand(() => { }), (Func<Vector>)(() => position), position, (Action)(() => { }), (Action<MovementSegment>)(_ => { })],
            "write", "readPosition", "requested", "ensureCanMove", "record");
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
