using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using App;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class ItemKindDefinitionHttpTests
{
    private const string Match = "described-items";
    private const string StorageMatch = "restored-items";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Custom_Descriptions_Override_Only_The_Corresponding_Stock_Kind()
    {
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            await File.WriteAllTextAsync(Path.Combine(folder.FullName, "Ship.json"), """
                {"Destroyed":{"default":{"type":"bool","value":true},"snapshot":true}}
                """);
            await using var source = new ItemKindDefinitionTestHost(folder.FullName, Match);
            using var player = Player(source, Match, "p1");
            await Create(player, "ship", "Ship");
            await source.Game(Match).Enqueue(() =>
            {
                var definitions = Ioc.Resolve<IItemKindDefinitions>(ItemDependencies.KindDefinitions);
                Assert.NotNull(definitions.Find("Tanker"));
                Assert.Equal(true, Items().Get("ship").GetProperty("Destroyed"));
            }).WaitAsync(Timeout);
        }
        finally { folder.Delete(recursive: true); }
    }

    [Fact]
    public async Task CreateItem_Applies_Defaults_Validates_Explicit_Values_And_Saves_The_Declared_Schema()
    {
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            await File.WriteAllTextAsync(Path.Combine(folder.FullName, "Probe.json"), """
                {
                  "Charge": { "default": { "type": "int", "value": 3 }, "snapshot": true, "minimum": 0 },
                  "Serial": { "required": true, "snapshot": true },
                  "Comment": {}
                }
                """);
            await using var source = new ItemKindDefinitionTestHost(folder.FullName, Match);
            using var player = Player(source, Match, "p1");
            await Create(player, "default", "Probe", ("Serial", "string", "p"), ("Comment", "string", "temporary"));
            await Create(player, "explicit", "Probe", ("Serial", "string", "q"), ("Charge", "int", 8));
            await Create(player, "missing", "Probe");
            await Create(player, "negative", "Probe", ("Serial", "string", "r"), ("Charge", "int", -1));
            await Create(player, "wrong-type", "Probe", ("Serial", "string", "s"), ("Charge", "string", "bad"));
            await Create(player, "legacy", "Ship", ("Fuel", "int", 4));

            await source.Game(Match).Enqueue(() =>
            {
                Assert.Equal(new[] { "default", "explicit", "legacy" }, Items().GetSnapshot()
                    .Select(item => (string)item.GetProperty("Id")).Order(StringComparer.Ordinal));
                Assert.Equal(3, Items().Get("default").GetProperty("Charge"));
                Assert.Equal(8, Items().Get("explicit").GetProperty("Charge"));
                Assert.Equal(false, Items().Get("legacy").GetProperty("Destroyed"));
                Assert.Throws<ArgumentException>(() => Ioc.Resolve<IItemKindDefinitions>(ItemDependencies.KindDefinitions, "unexpected"));
            }).WaitAsync(Timeout);

            var store = new MemorySnapshotStore(new());
            await source.Runtime.SnapshotAndStop(store).WaitAsync(Timeout);
            await using var destination = new ItemKindDefinitionTestHost(folder.FullName);
            using var started = Player(destination, Match, "p1");
            await destination.Runtime.Restore(store).WaitAsync(Timeout);
            await destination.Game(Match).Enqueue(() =>
            {
                Assert.Equal(3, Items().Get("default").GetProperty("Charge"));
                Assert.Equal("p", Items().Get("default").GetProperty("Serial"));
                Assert.Equal(8, Items().Get("explicit").GetProperty("Charge"));
                Assert.Throws<KeyNotFoundException>(() => Items().Get("default").GetProperty("Comment"));
            }).WaitAsync(Timeout);
        }
        finally { folder.Delete(recursive: true); }
    }

    [Fact]
    public async Task Default_Ship_Description_Restores_Missing_And_Explicit_Destroyed_Values()
    {
        var store = new MemorySnapshotStore(new());
        store.Save(StorageMatch, """
            {"gameId":"restored-items","commands":[],"items":[
                {"id":"old","kind":"Ship","properties":{"Owner":{"type":"string","value":"p1"},"Fuel":{"type":"int","value":4}}},
                {"id":"explicit","kind":"Ship","properties":{"Owner":{"type":"string","value":"p1"},"Fuel":{"type":"int","value":4},"Destroyed":{"type":"bool","value":true}}}
            ]}
            """);
        await using var destination = new ItemKindDefinitionTestHost(null);
        using var player = Player(destination, StorageMatch, "p1");
        await destination.Runtime.Restore(store).WaitAsync(Timeout);
        await destination.Game(StorageMatch).Enqueue(() =>
        {
            Assert.Equal(false, Items().Get("old").GetProperty("Destroyed"));
            Assert.Equal(true, Items().Get("explicit").GetProperty("Destroyed"));
            Assert.Equal("Ship", Ioc.Resolve<IItemKindDefinitions>(ItemDependencies.KindDefinitions).Find("Ship")!.Kind);
        }).WaitAsync(Timeout);
    }

    [Fact]
    public async Task Starting_Fleet_Snapshot_Combines_Template_And_Description_Fields()
    {
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            await File.WriteAllTextAsync(Path.Combine(folder.FullName, "Ship.json"), """
                {
                  "Destroyed": { "default": { "type": "bool", "value": false }, "snapshot": true },
                  "Shield": { "default": { "type": "int", "value": 5 }, "snapshot": true }
                }
                """);
            await using var source = new ItemKindDefinitionTestHost(folder.FullName);
            using var first = Player(source, Match, "p1");
            using var second = Player(source, Match, "p2");
            var rules = $"/games/{Match}/rules";
            using var lobby = await first.PostAsJsonAsync(rules + "/lobby", new[] { "p1", "p2" });
            lobby.EnsureSuccessStatusCode();
            using var proposal = await first.PutAsJsonAsync(rules, new
            {
                parameters = new Dictionary<string, object>
                {
                    ["Fleet.Starting"] = new { fleets = new { p1 = new[] { "fighter" }, p2 = new[] { "fighter" } } }
                }
            });
            proposal.EnsureSuccessStatusCode();
            foreach (var player in new[] { first, second })
            {
                using var approved = await player.PostAsync(rules + "/1/confirm", null);
                approved.EnsureSuccessStatusCode();
            }
            using var started = await first.PostAsync(rules + "/1/start", null);
            started.EnsureSuccessStatusCode();
            var snapshot = await source.Game(Match).PauseAndSnapshot().WaitAsync(Timeout);
            var items = JsonNode.Parse(snapshot)!["items"]!.AsArray();
            Assert.Equal(2, items.Count);
            Assert.All(items, item =>
            {
                Assert.Equal(5, item!["properties"]!["Shield"]!["value"]!.GetValue<int>());
                Assert.Equal(20, item["properties"]!["Fuel"]!["value"]!.GetValue<int>());
            });
            var store = new MemorySnapshotStore(new());
            store.Save(Match, snapshot);
            await using var destination = new ItemKindDefinitionTestHost(folder.FullName);
            using var restored = Player(destination, Match, "p1");
            await destination.Runtime.Restore(store).WaitAsync(Timeout);
            await destination.Game(Match).Enqueue(() => Assert.All(Items().GetSnapshot(), item =>
            {
                Assert.Equal(5, item.GetProperty("Shield"));
                Assert.Equal(20, item.GetProperty("Fuel"));
            })).WaitAsync(Timeout);
        }
        finally { folder.Delete(recursive: true); }
    }

    [Theory]
    [InlineData("null", "Expected a definition")]
    [InlineData("{\"Id\":{}}", "Invalid field")]
    [InlineData("{\"Optional\":{\"snapshot\":true}}", "Invalid field")]
    public async Task Invalid_Descriptions_Fail_At_Server_Startup(string descriptor, string message)
    {
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            await File.WriteAllTextAsync(Path.Combine(folder.FullName, "Probe.json"), descriptor);
            var error = Assert.Throws<FormatException>(() => ServerComposition.Create(new ServerOptions { ItemKindDefinitionsPath = folder.FullName }));
            Assert.Contains(message, error.Message);
        }
        finally { folder.Delete(recursive: true); }
    }

    private static IGameItemStorage Items() => Ioc.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage);

    private static HttpClient Player(ItemKindDefinitionTestHost host, string game, string player)
    {
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AuthenticationTests.Token(player, game));
        return client;
    }

    private static async Task Create(HttpClient player, string id, string kind, params (string Name, string Type, object Value)[] values)
    {
        var properties = values.Append((Name: "Owner", Type: "string", Value: (object)"p1"))
            .ToDictionary(property => property.Name, property => new { type = property.Type, value = property.Value });
        using var response = await player.PostAsJsonAsync("/messages", new
        {
            gameId = Match, command = "CreateItem", args = new { id, kind, properties }
        });
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }
}
