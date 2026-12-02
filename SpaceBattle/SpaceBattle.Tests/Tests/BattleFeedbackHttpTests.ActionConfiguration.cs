using System.Net.Http.Json;
using App;
using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleFeedbackHttpTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_Registered_Action_Source_Changes_Default_Steps_And_Specifications(bool replaceAll)
    {
        var rotate = GeneratedNames.CommandDependency(typeof(RotateCommand));
        var initial = new Mock<IActionConfigurationSource>();
        initial.Setup(source => source.Read()).Returns([new ActionConfiguration("Rotation", () => [])]);
        var replacement = new Mock<IActionConfigurationSource>();
        replacement.Setup(source => source.Read()).Returns([
            new ActionConfiguration("Rotation", () => [rotate, rotate]),
            new ActionConfiguration("Tick", () => ["World.BeforeCollisions", "World.AdvanceMovement", "World.CheckCollisions", "World.AfterCollisions"])]);
        await using var factory = new Factory
        {
            ActionSources = [initial.Object, replacement.Object],
            ReplaceActionSources = replaceAll
        };
        using var first = Player(factory, "p1");
        using var second = Player(factory, "p2");
        var host = await Start(factory, first, second);

        await host.Enqueue(() => Assert.Equal(new[] { rotate, rotate }, Ioc.Resolve<string[]>("Specs.Rotation")))
            .WaitAsync(Timeout);
        var receipt = await Settled(first, await Order(first, new { id = "s1", action = "Rotation" }));
        Assert.Equal(OrderExecutionStatus.Executed, receipt.Status);
        var state = await first.GetFromJsonAsync<BattleObservation>(Path + "/state");
        Assert.Equal(2, state!.Items.Single(item => item.Id == "s1").Direction);
    }
}
