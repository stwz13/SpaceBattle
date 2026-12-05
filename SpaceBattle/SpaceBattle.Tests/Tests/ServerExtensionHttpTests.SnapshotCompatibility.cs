using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class ServerExtensionHttpTests
{
    [Fact]
    public async Task Transfer_Rejects_Missing_Snapshot_Rules_And_Then_Preserves_State_On_A_Compatible_Server()
    {
        await using var source = new Factory();
        using var one = Player(source, "p1");
        using var two = Player(source, "p2");
        await Start(one, two);
        await Ship(one, "s1", "p1");
        await Ship(two, "s2", "p2");
        await source.Extension.PhasesReady.Task.WaitAsync(Timeout);

        await using var destination = new Factory();
        await using var incompatible = destination.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            var registration = services.Single(descriptor => descriptor.ServiceType == typeof(IGameRuleParameter) &&
                descriptor.ImplementationInstance is IGameRuleParameter { Name: "Tests.TickProbe" });
            services.Remove(registration);
        }));
        using var unsupported = incompatible.CreateClient();
        var incompatibleRuntime = incompatible.Services.GetRequiredService<IServerApplication>().Runtime;
        var remote = Assert.IsAssignableFrom<IRemoteServer>(incompatibleRuntime);
        var failure = await Assert.ThrowsAsync<FormatException>(() => source.Runtime.Transfer(Match, remote).WaitAsync(Timeout));
        Assert.Contains("Tests.TickProbe", failure.Message);
        Assert.Throws<KeyNotFoundException>(() => incompatibleRuntime.Find(Match));
        Assert.Equal(GameHostState.Running, source.Host.State);

        using var restored = Player(destination, "p1");
        await source.Runtime.Transfer(Match, Assert.IsAssignableFrom<IRemoteServer>(destination.Runtime)).WaitAsync(Timeout);
        await destination.Extension.PhasesReady.Task.WaitAsync(Timeout);
        Assert.Equal(18, destination.Extension.RestoredMarker);
        Assert.Equal(GameHostState.Moved, source.Host.State);
    }

    [Fact]
    public async Task Snapshot_With_Tick_State_Requires_A_Battle_Simulation()
    {
        await using var source = new Factory();
        using var one = Player(source, "p1");
        using var two = Player(source, "p2");
        await Start(one, two);
        var snapshot = JsonNode.Parse(await source.Host.PauseAndSnapshot().WaitAsync(Timeout))!;
        var rules = snapshot["extensions"]!["actionRules"]!.AsObject();
        Assert.True(rules.Remove("fleetParticipants"));
        rules["tickRules"] = new JsonObject { ["Tests.TickProbe"] = new JsonObject { ["Marker"] = 18 } };
        snapshot["extensions"]!.AsObject().Remove("pluginState");

        await using var destination = new Factory();
        using var client = Player(destination, "p1");
        var storage = new MemorySnapshotStore(new());
        storage.Save(Match, snapshot.ToJsonString());
        var failure = await Assert.ThrowsAsync<FormatException>(() => destination.Runtime.Restore(storage).WaitAsync(Timeout));
        Assert.Contains("battle simulation", failure.Message);
        Assert.Throws<KeyNotFoundException>(() => destination.Runtime.Find(Match));
    }
}
