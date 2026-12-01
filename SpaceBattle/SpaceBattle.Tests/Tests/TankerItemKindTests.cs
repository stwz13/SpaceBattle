using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using App;
using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class TankerItemKindTests
{
    private const string GameId = "refuelling-kind";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Configured_Tanker_Uses_The_Same_Refuel_Contract_As_Another_Source()
    {
        await using var host = new ItemKindDefinitionTestHost(null, GameId);
        using var player = Player(host, "p1");
        await host.Game(GameId).Enqueue(() =>
        {
            var creator = Ioc.Resolve<IItemCreator>(ItemDependencies.Creator);
            var tanker = creator.Create("Tanker", "test-tanker", new Dictionary<string, object> { ["Owner"] = "p1" });
            var adapter = Ioc.Resolve<IRefuelSource>(GeneratedNames.AdapterDependency(typeof(IRefuelSource)), tanker);
            var other = new Mock<IRefuelSource>();
            other.SetupProperty(source => source.FuelReserve);
            other.SetupGet(source => source.RefuelAmount).Returns(adapter.RefuelAmount);

            foreach (var (reserve, transferred) in new[] { (60, 20), (7, 7), (0, 0) })
            {
                foreach (var source in new[] { adapter, other.Object })
                {
                    source.FuelReserve = reserve;
                    var recipient = new Mock<IRefuelTarget>();
                    recipient.SetupProperty(target => target.Fuel, 3);
                    new RefuelCommand(recipient.Object, source).Execute();
                    Assert.Equal(3 + transferred, recipient.Object.Fuel);
                    Assert.Equal(reserve - transferred, source.FuelReserve);
                    Assert.Equal(20, source.RefuelAmount);
                }
                Assert.Equal(reserve - transferred, tanker.GetProperty("FuelReserve"));
            }
        }).WaitAsync(Timeout);
    }

    [Fact]
    public async Task Refuel_Checks_Both_Roles_And_Continues_From_The_Saved_Reserve()
    {
        await using var source = new ItemKindDefinitionTestHost(null);
        using var first = Player(source, "p1");
        using var second = Player(source, "p2");
        await Start(first, second);
        await Create(first, "tanker", "Tanker", "p1");
        await Create(first, "ally", "Ship", "p1", 4);
        await Create(second, "enemy", "Ship", "p2", 9);
        await source.Game(GameId).Enqueue(() =>
        {
            Assert.Equal(60, Items().Get("tanker").GetProperty("FuelReserve"));
            Assert.Equal(20, Items().Get("tanker").GetProperty("RefuelAmount"));
        }).WaitAsync(Timeout);

        await Refuel(first, "enemy");
        await Refuel(second, "enemy");
        await source.Game(GameId).Enqueue(() =>
        {
            Assert.Equal(60, Items().Get("tanker").GetProperty("FuelReserve"));
            Assert.Equal(9, Items().Get("enemy").GetProperty("Fuel"));
        }).WaitAsync(Timeout);

        await Refuel(first, "ally");
        await source.Game(GameId).Enqueue(() =>
        {
            Assert.Equal(40, Items().Get("tanker").GetProperty("FuelReserve"));
            Assert.Equal(24, Items().Get("ally").GetProperty("Fuel"));
        }).WaitAsync(Timeout);

        var store = new MemorySnapshotStore(new());
        await source.Runtime.SnapshotAndStop(store).WaitAsync(Timeout);
        await using var destination = new ItemKindDefinitionTestHost(null);
        using var restored = Player(destination, "p1");
        await destination.Runtime.Restore(store).WaitAsync(Timeout);
        await Refuel(restored, "ally");
        await destination.Game(GameId).Enqueue(() =>
        {
            Assert.Equal(20, Items().Get("tanker").GetProperty("FuelReserve"));
            Assert.Equal(44, Items().Get("ally").GetProperty("Fuel"));
            Assert.Equal(9, Items().Get("enemy").GetProperty("Fuel"));
        }).WaitAsync(Timeout);
    }

    private static IGameItemStorage Items() => Ioc.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage);

    private static HttpClient Player(ItemKindDefinitionTestHost host, string player)
    {
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AuthenticationTests.Token(player, GameId));
        return client;
    }

    private static async Task Start(HttpClient first, HttpClient second)
    {
        var path = $"/games/{GameId}/rules";
        using var lobby = await first.PostAsJsonAsync(path + "/lobby", new[] { "p1", "p2" });
        lobby.EnsureSuccessStatusCode();
        using var proposal = await first.PutAsJsonAsync(path, new Dictionary<string, string[]>());
        proposal.EnsureSuccessStatusCode();
        foreach (var client in new[] { first, second })
        {
            using var approval = await client.PostAsync(path + "/1/confirm", null);
            approval.EnsureSuccessStatusCode();
        }
        using var started = await first.PostAsync(path + "/1/start", null);
        started.EnsureSuccessStatusCode();
    }

    private static Task Create(HttpClient client, string id, string kind, string owner, int? fuel = null)
    {
        var properties = new Dictionary<string, object> { ["Owner"] = new { type = "string", value = owner } };
        if (fuel is not null) properties.Add("Fuel", new { type = "int", value = fuel });
        return Send(client, "CreateItem", new { id, kind, properties });
    }

    private static Task Refuel(HttpClient client, string target) => Send(client, FleetOrderCommand.Name, new
    {
        id = "tanker", action = "Refuel", roles = new Dictionary<string, string> { ["Target"] = target }
    });

    private static async Task Send(HttpClient client, string command, object args)
    {
        using var response = await client.PostAsJsonAsync("/messages", new { gameId = GameId, command, args });
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }
}
