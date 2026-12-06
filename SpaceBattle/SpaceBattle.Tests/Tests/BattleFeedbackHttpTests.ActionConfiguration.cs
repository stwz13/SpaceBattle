using System.Net.Http.Json;
using App;
using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleFeedbackHttpTests
{
    [Fact]
    public async Task The_Selected_Composition_Uses_Only_Steps_Declared_By_The_Plugin()
    {
        var rotate = GeneratedNames.CommandDependency(typeof(RotateCommand));
        await using var factory = new Factory();
        using var first = Player(factory, "p1");
        using var second = Player(factory, "p2");
        var host = await Start(factory, first, second, new
        {
            actions = new Dictionary<string, string[]> { ["Rotation"] = [rotate, rotate] }
        });
        await host.Enqueue(() => Assert.Equal(2, Ioc.Resolve<string[]>("Specs.Rotation").Length)).WaitAsync(Timeout);
        var receipt = await Settled(first, await Order(first, new { id = "s1", action = "Rotation" }));
        Assert.Equal(OrderExecutionStatus.Executed, receipt.Status);
        var state = await first.GetFromJsonAsync<BattleObservation>(Path + "/state");
        Assert.Equal(2, state!.Items.Single(item => item.Id == "s1").Direction);
    }
}
