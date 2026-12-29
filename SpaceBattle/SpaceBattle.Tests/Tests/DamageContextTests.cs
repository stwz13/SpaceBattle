using App;
using SpaceBattle.Lib;
using SpaceBattle.Plugins;

namespace SpaceBattle.Tests;

public class DamageContextTests : BattlePluginTest
{
    public DamageContextTests()
    {
        new RegisterIoCDependencyCodeGeneration().Execute();
        BattleTestPlugins.Install(new DamagePlugin());
    }

    private static TestGameItem Ship(int x, int y, int health)
    {
        var ship = new TestGameItem();
        ship.SetProperty("Position", new Vector(x, y));
        ship.SetProperty("Velocity", new Vector(0, 0));
        ship.SetProperty("Health", health);
        ship.SetProperty("Destroyed", false);
        return ship;
    }

    private static TestGameItem Torpedo(int x, int y, int damage)
    {
        var torpedo = new TestGameItem();
        torpedo.SetProperty("Position", new Vector(x, y));
        torpedo.SetProperty("Velocity", new Vector(-1, 0));
        torpedo.SetProperty("Damage", damage);
        return torpedo;
    }

    private static ICommandContext Context(IGameItem target, IGameItem source) => new CommandContext(
        new Dictionary<string, IGameItem> { ["Target"] = target, ["Source"] = source });

    private static global::Platform.Runtime.ICommand Hit(ICommandContext context) =>
        Ioc.Resolve<global::Platform.Runtime.ICommand>("Context.Hit", context);

    [Fact]
    public void Hit_Reduces_Health_Of_The_Target_By_The_Damage_Of_The_Source()
    {
        var ship = Ship(10, 3, 10);

        Hit(Context(ship, Torpedo(15, 3, 4))).Execute();

        Assert.Equal(6, ship.GetProperty("Health"));
        Assert.Equal(false, ship.GetProperty("Destroyed"));
    }

    [Fact]
    public void Hit_Destroys_The_Target_When_Health_Is_Spent()
    {
        var ship = Ship(10, 3, 4);

        Hit(Context(ship, Torpedo(15, 3, 9))).Execute();

        Assert.Equal(0, ship.GetProperty("Health"));
        Assert.Equal(true, ship.GetProperty("Destroyed"));
    }

    [Fact]
    public void Source_Is_Not_Changed_By_A_Hit()
    {
        var torpedo = Torpedo(15, 3, 4);

        Hit(Context(Ship(10, 3, 10), torpedo)).Execute();

        Assert.Equal(4, torpedo.GetProperty("Damage"));
        Assert.Equal(new Vector(15, 3), torpedo.GetProperty("Position"));
    }

    [Fact]
    public void Roles_Decide_Who_Is_Damaged()
    {
        var ship = Ship(10, 3, 10);
        var torpedo = Torpedo(15, 3, 4);
        torpedo.SetProperty("Health", 7);
        ship.SetProperty("Damage", 2);

        Hit(Context(torpedo, ship)).Execute();

        Assert.Equal(10, ship.GetProperty("Health"));
        Assert.Equal(5, torpedo.GetProperty("Health"));
    }

    [Fact]
    public void Missing_Role_Fails_When_The_Action_Is_Created()
    {
        var context = new CommandContext(new Dictionary<string, IGameItem> { ["Target"] = Ship(10, 3, 10) });

        Assert.Throws<KeyNotFoundException>(() => Hit(context));
    }
}
