using App;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public class MovementComputedVelocityTests : BattlePluginTest
{
    public MovementComputedVelocityTests()
    {
        new RegisterIoCDependencyCodeGeneration().Execute();
        new RegisterIoCDependencyMacroCommand().Execute();
        new RegisterIoCDependencyActionComposition().Execute();
        new RegisterIoCDependencyActionConfigurations(Path.Combine(AppContext.BaseDirectory, "Config")).Execute();
        BattleTestPlugins.InstallMovement();
    }

    private static TestGameItem Ship(int speed, int direction)
    {
        var ship = new TestGameItem();
        ship.Properties["Position"] = new Vector(12, 5);
        ship.Properties["Speed"] = speed;
        ship.Properties["Direction"] = new Angle(direction);
        ship.Properties["Fuel"] = 10;
        ship.Properties["FuelConsumption"] = 3;
        return ship;
    }

    private static global::Platform.Runtime.ICommand Movement(IGameItem ship) =>
        Ioc.Resolve<global::Platform.Runtime.ICommand>("Commands.Action", "Movement", ship);

    [Theory]
    [InlineData(10, 0, 22, 5)]
    [InlineData(10, 2, 12, 15)]
    [InlineData(10, 4, 2, 5)]
    [InlineData(10, 6, 12, -5)]
    public void Movement_Moves_The_Ship_By_The_Velocity_Computed_From_Speed_And_Direction(
        int speed, int direction, int x, int y)
    {
        var ship = Ship(speed, direction);

        Movement(ship).Execute();

        Assert.Equal(new Vector(x, y), ship.Properties["Position"]);
        Assert.Equal(7, ship.Properties["Fuel"]);
        Assert.False(ship.Properties.ContainsKey("Velocity"));
    }

    [Fact]
    public void Movement_Without_Speed_Fails_And_Leaves_The_Ship_Unchanged()
    {
        var ship = Ship(10, 0);
        ship.Properties.Remove("Speed");

        Assert.Throws<KeyNotFoundException>(() => Movement(ship).Execute());

        Assert.Equal(new Vector(12, 5), ship.Properties["Position"]);
        Assert.Equal(10, ship.Properties["Fuel"]);
    }
}
