using Moq;
using System.Text.Json;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class ItemSpeedTests
{
    [Fact]
    public void Stored_velocity_precedes_settings_then_falls_back_to_speed()
    {
        var item = new TestGameItem();
        item.SetProperty("Kind", "Cruiser");
        item.SetProperty("Speed", 7);
        item.SetProperty("Direction", new Angle(0));
        var rule = new ShipSpeedRule();
        var zero = JsonSerializer.SerializeToElement(0);
        IItemSpeed[] skipped = [new ConfiguredItemSpeed("Ship", zero, rule),
            new ConfiguredItemSpeed("Cruiser", default, rule)];
        Assert.Equal(new Vector(7, 0), ItemVelocity.Read(item, skipped));
        Assert.Equal(new Vector(0, 0), ItemVelocity.Read(item, [.. skipped, new ConfiguredItemSpeed("Cruiser", zero, rule)]));
        item.SetProperty("Velocity", new Vector(5, 2));
        Assert.Equal(new Vector(5, 2), ItemVelocity.Read(item, [new Mock<IItemSpeed>(MockBehavior.Strict).Object]));
    }

    [Fact]
    public async Task Game_scope_resolves_distinct_provider_keys_by_contract()
    {
        await using var fixture = new RuntimeFixture(1);
        using (fixture.Scope.Enter()) new RegisterIoCDependencyMacroCommand().Execute();
        var read = GamePluginService<Func<int>>.Declare("Plugins.Test.ReadSpeed");
        var package = GamePluginPackage.Prepare("speeds", [new GameMechanic(r =>
        {
            r.RegisterService(GamePluginService<IItemSpeed>.Declare("Plugins.Test.Skip"), _ => Mock.Of<IItemSpeed>());
            r.RegisterService(GamePluginService<IItemSpeed>.Declare("Plugins.Test.Speed"), _ =>
                Mock.Of<IItemSpeed>(provider => provider.Read(It.IsAny<IGameItem>()) == 9));
            r.RegisterService(read, services => () =>
            {
                var item = new TestGameItem();
                item.SetProperty("Direction", new Angle(0));
                return ItemVelocity.Read(item, services.ResolveAll<IItemSpeed>()).Coordinates[0];
            });
        })]);
        await fixture.Runtime.Start("speeds").Enqueue(() =>
        {
            RegisterIoCDependencyGamePlugins.Activate(package);
            Assert.Equal(9, App.Ioc.Resolve<Func<int>>(read.Key)());
        }).WaitAsync(TimeSpan.FromSeconds(10));
    }
}
