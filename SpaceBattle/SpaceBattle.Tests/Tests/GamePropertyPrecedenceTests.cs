using App;
using SpaceBattle.Lib;
using System.Text.Json;

namespace SpaceBattle.Tests;

public sealed class GamePropertyPrecedenceTests
{
    private static readonly GameObjectRuleProperty<int> Turn =
        GameObjectRuleProperty<int>.For<IRotating, Angle>(nameof(IRotating.AngularVelocity), (steps, _) => new Angle(steps));

    private sealed class DefaultTurn() : GameObjectRuleParameter<int>("DefaultTurn", "Ship", value => value.GetInt32(), [Turn]);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Explicit_turn_overrides_the_module_default_in_either_order(bool defaultFirst)
    {
        await using var fixture = new RuntimeFixture(1);
        var host = fixture.Runtime.Start("game");
        await host.Enqueue(() =>
        {
            new RegisterIoCDependencyGameActionRules(new GameActionRules(new Dictionary<string, string[]>())).Execute();
            var defaults = new DefaultTurn();
            var configured = new GameObjectRuleParameter<int>("Ship", value => value.GetInt32(), Turn);
            var first = defaultFirst ? defaults : configured;
            var second = defaultFirst ? configured : defaults;
            first.Install(JsonSerializer.SerializeToElement(defaultFirst ? 1 : 3));
            Assert.Throws<ArgumentException>(() => first.Install(JsonSerializer.SerializeToElement(4)));
            second.Install(JsonSerializer.SerializeToElement(defaultFirst ? 3 : 1));

            var property = typeof(IRotating).GetProperty(nameof(IRotating.AngularVelocity))!;
            var key = GeneratedNames.PropertyDependency(typeof(IRotating), property);
            var ship = new GameItem(new Dictionary<string, object> { ["Kind"] = "Ship" });
            Assert.Equal(3, Ioc.Resolve<Angle>(key, ship).Numerator);
        }).WaitAsync(TimeSpan.FromSeconds(10));
    }
}
