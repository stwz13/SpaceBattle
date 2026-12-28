using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using App;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class GameInputFacadeHttpTests
{
    [Theory]
    [InlineData("{\"id\":\"probe\",\"kind\":\"Probe\"}")]
    [InlineData("{\"id\":\"probe\",\"kind\":\"Probe\",\"properties\":null}")]
    public void Items_Without_Explicit_Properties_Have_An_Empty_Property_Map(string json)
    {
        var item = GameInputFacade.Default.ReadItem(json);

        Assert.Equal("probe", item.Id);
        Assert.Equal("Probe", item.Kind);
        Assert.Empty(item.Properties);
    }

    [Theory]
    [InlineData("{\"gameId\":\"match\",\"items\":{},\"commands\":[]}")]
    [InlineData("{\"gameId\":\"match\",\"items\":[],\"commands\":null}")]
    public void Snapshots_Require_Arrays_For_Objects_And_Pending_Commands(string json)
    {
        var error = Assert.Throws<FormatException>(() => GameInputFacade.Default.ReadSnapshot(json));

        Assert.Contains("array", error.Message);
    }

    private const string Match = "format-match";
    private const string Rules = "/games/" + Match + "/rules";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Built_In_Item_Definitions_Use_The_Active_Input_Facade(bool alternate)
    {
        var standard = new JsonGameInputReader();
        var reader = new Mock<IGameInputFormatReader>();
        reader.SetupGet(value => value.Format).Returns(standard.Format);
        reader.Setup(value => value.Read(It.IsAny<string>())).Returns((string document) =>
            standard.Read(document.Contains("\"Destroyed\"", StringComparison.Ordinal)
                ? document.Replace("\"value\": false", "\"value\": true", StringComparison.Ordinal)
                : document));
        await using var model = new ItemKindDefinitionTestHost(null, Match);
        await using var host = model.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            if (alternate) services.AddShared<IGameInputFacade>(new GameInputFacade([reader.Object]));
        }));
        using var player = Player(host, "p1");

        using var created = await player.PostAsJsonAsync("/messages", new
        {
            gameId = Match, command = "CreateItem", args = new
            {
                id = "s1", kind = "Ship",
                properties = new Dictionary<string, object> { ["Owner"] = new { type = "string", value = "p1" } }
            }
        });

        Assert.Equal(HttpStatusCode.Accepted, created.StatusCode);
        var game = Game(host.Services.GetRequiredService<IServerApplication>());
        await game.Enqueue(() => Assert.Equal(alternate,
            Ioc.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage).Get("s1").GetProperty("Destroyed")))
            .WaitAsync(Timeout);
    }

    [Theory]
    [InlineData("json")]
    [InlineData("testxml")]
    public async Task Registered_Formats_Use_The_Same_Rule_Item_And_Restore_Pipeline(string format)
    {
        var folder = Directory.CreateTempSubdirectory();
        var definition = Path.Combine(folder.FullName, "Probe." + format);
        try
        {
            await File.WriteAllTextAsync(definition, Encode(format, """
                {
                  "Direction": { "default": { "type": "angle", "value": 0 }, "snapshot": true },
                  "AngularVelocity": { "default": { "type": "angle", "value": 1 }, "snapshot": true },
                  "Charge": { "default": { "type": "int", "value": 3 }, "required": true, "minimum": 0, "snapshot": true }
                }
                """));
            await using var model = new ItemKindDefinitionTestHost(folder.FullName);
            await using var source = WithFormats(model);
            using var first = Player(source, "p1");
            using var second = Player(source, "p2");
            using var lobby = await first.PostAsJsonAsync(Rules + "/lobby", new[] { "p1", "p2" });
            lobby.EnsureSuccessStatusCode();
            using var invalid = await first.PutAsync(Rules, new StringContent("{}", Encoding.UTF8, "application/unsupported"));
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            using var malformed = await first.PostAsync("/messages", new StringContent("<", Encoding.UTF8, "application/testxml"));
            Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
            using var proposal = await first.PutAsync(Rules, Body(format, """
                {"plugins":["test-format"],"parameters":{"objects.Probe":{"turnSteps":2},"future":{"values":[null,true,false,1e100,"ok"]}}}
                """));
            proposal.EnsureSuccessStatusCode();
            foreach (var player in new[] { first, second })
            {
                using var confirmation = await player.PostAsync(Rules + "/1/confirm", null);
                confirmation.EnsureSuccessStatusCode();
            }
            using var started = await first.PostAsync(Rules + "/1/start", null);
            started.EnsureSuccessStatusCode();

            using var tampered = await second.PostAsync("/messages", Body(format, """
                {"gameId":"format-match","command":"CreateItem","args":{"id":"forbidden","kind":"Probe",
                "properties":{"Owner":{"type":"string","value":"p1"}}}}
                """));
            Assert.Equal(HttpStatusCode.Accepted, tampered.StatusCode);
            using var created = await first.PostAsync("/messages", Body(format, """
                {"gameId":"format-match","command":"CreateItem","args":{"id":"probe","kind":"Probe",
                "properties":{"Owner":{"type":"string","value":"p1"}}}}
                """));
            Assert.Equal(HttpStatusCode.Accepted, created.StatusCode);
            await Rotate(first, format);
            var application = source.Services.GetRequiredService<IServerApplication>();
            await Game(application).Enqueue(() => AssertProbe(2)).WaitAsync(Timeout);

            var store = new MemorySnapshotStore(new());
            await application.Runtime.SnapshotAndStop(store).WaitAsync(Timeout);
            if (format != "json") store.Save(Match, "#!spacebattle-format " + format + "\n" + Encode(format, store.Load(Match)));
            await using var targetModel = new ItemKindDefinitionTestHost(folder.FullName);
            await using var target = WithFormats(targetModel);
            using var restored = Player(target, "p1");
            var targetApplication = target.Services.GetRequiredService<IServerApplication>();
            await targetApplication.Runtime.Restore(store).WaitAsync(Timeout);
            await Rotate(restored, format);
            await Game(targetApplication).Enqueue(() =>
            {
                AssertProbe(4);
                var input = Ioc.Resolve<IGameInputFacade>(GameInputDependencies.Facade);
                Assert.Same(target.Services.GetRequiredService<IGameInputFacade>(), input);
                Assert.Throws<ArgumentException>(() => Ioc.Resolve<IGameInputFacade>(GameInputDependencies.Facade, "unexpected"));
            }).WaitAsync(Timeout);
            var snapshot = await Game(targetApplication).PauseAndSnapshot().WaitAsync(Timeout);
            using var document = JsonDocument.Parse(snapshot);
            var parameters = document.RootElement.GetProperty("extensions").GetProperty("actionRules").GetProperty("parameters");
            Assert.Equal("1e100", parameters.GetProperty("future").GetProperty("values")[3].GetRawText());
        }
        finally
        {
            File.Delete(definition);
            folder.Delete();
        }
    }

    [Theory]
    [InlineData("[1,2]")]
    [InlineData("{\"actions\":{},\"parameters\":null}")]
    [InlineData("{\"actions\":{},\"extra\":true}")]
    [InlineData("{\"Rotation\":[1]}")]
    public void The_Facade_Rejects_Malformed_Rules(string payload) =>
        Assert.Throws<FormatException>(() => GameInputFacade.Default.ReadRules(payload));

    [Fact]
    public async Task External_Adapter_Schema_Uses_The_Registered_Format_Reader()
    {
        var folder = Directory.CreateTempSubdirectory();
        var schema = Path.Combine(folder.FullName, "schema.testxml");
        try
        {
            await File.WriteAllTextAsync(schema, Encode("testxml", """
                {"charge":{"view":"SpaceBattle.Tests.IExternalCharge","property":"Charge","type":"integer"}}
                """));
            await using var model = new ItemKindDefinitionTestHost(null);
            await using var host = model.WithWebHostBuilder(builder => builder
                .ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                    new Dictionary<string, string?> { ["GameRules:ObjectSchema"] = schema }))
                .ConfigureServices(services =>
                {
                    services.AddShared<IGameInputFormatReader, TestXmlGameInputReader>();
                    services.AddGameRuleAdapter(RegisterIoCDependencyGameRuleAdapter.Generate<IExternalCharge>());
                }));
            using var first = Player(host, "p1");
            using var lobby = await first.PostAsJsonAsync(Rules + "/lobby", new[] { "p1", "p2" });
            lobby.EnsureSuccessStatusCode();
            using var proposed = await first.PutAsync(Rules, Body("testxml", """
                {"parameters":{"objects.Probe":{"charge":6}}}
                """));
            proposed.EnsureSuccessStatusCode();
        }
        finally
        {
            File.Delete(schema);
            folder.Delete();
        }
    }

    [Fact]
    public void Format_Registration_And_Snapshot_Header_Validate_Their_Input()
    {
        Assert.Throws<ArgumentNullException>(() => new GameInputFacade(null!));
        Assert.Throws<ArgumentException>(() => new GameInputFacade([new JsonGameInputReader(), new JsonGameInputReader()]));
        Assert.Throws<FormatException>(() => GameInputFacade.Default.ReadSnapshot("#!spacebattle-format testxml"));
        Assert.Throws<FormatException>(() => GameInputFacade.Default.ReadSnapshot("#!spacebattle-format missing\n{}"));
        Assert.IsType<JsonException>(Assert.Throws<FormatException>(() =>
            GameInputFacade.Default.ReadDocument("{\"kind\":\"A\",\"kind\":\"B\"}")).InnerException);
        Assert.Throws<FormatException>(() => GameInputFacade.Default.ReadItemKind("{\"A\":{\"required\":1}}"));
        Assert.Throws<FormatException>(() => GameInputFacade.Default.ReadItemKind("{\"A\":{\"minimum\":1.2}}"));
        Assert.Throws<ArgumentNullException>("content", () => GameInputFacade.Default.ReadSnapshot(null!));
        Assert.Throws<ArgumentNullException>(() => TestServerComposition.Create(new ServerOptions(), null, null, null, null!));
        Assert.Equal("step", Assert.Single(GameInputFacade.Default.ReadRules("{\"Rotation\":[\"step\"]}").Actions["Rotation"]));
    }

    [Fact]
    public void An_Input_Reader_May_Expose_A_Native_Integer_Minimum()
    {
        var reader = new Moq.Mock<IGameInputFormatReader>(Moq.MockBehavior.Strict);
        reader.SetupGet(value => value.Format).Returns("native");
        reader.Setup(value => value.Read("schema")).Returns(new Dictionary<string, object?>
        {
            ["Fuel"] = new Dictionary<string, object?> { ["minimum"] = 2 }
        });
        var input = new GameInputFacade([reader.Object]);

        var properties = input.ReadItemKind("schema", "native");

        Assert.Equal(2, properties["Fuel"].Minimum);
        Assert.False(properties["Fuel"].Required);
    }

    [Theory]
    [InlineData("json")]
    [InlineData("testxml")]
    public async Task Restore_Rejects_A_Non_Object_Extension_Section_In_Either_Format(string format)
    {
        const string snapshot = """
            {"gameId":"format-match","items":[],"commands":[],"extensions":[{"counter":3}]}
            """;
        await using var model = new ItemKindDefinitionTestHost(null);
        await using var host = WithFormats(model);
        var runtime = host.Services.GetRequiredService<IServerApplication>().Runtime;
        var store = new MemorySnapshotStore(new());
        store.Save(Match, format == "json" ? snapshot : "#!spacebattle-format " + format + "\n" + Encode(format, snapshot));

        var error = await Assert.ThrowsAsync<FormatException>(() => runtime.Restore(store).WaitAsync(Timeout));

        Assert.Contains("extensions", error.Message);
        Assert.Empty(runtime.Games);
    }

    private static IManagedGameHost Game(IServerApplication app) => Assert.IsAssignableFrom<IManagedGameHost>(app.Runtime.Find(Match));

    private static void AssertProbe(int direction)
    {
        var store = Ioc.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage);
        var probe = Assert.Single(store.GetSnapshot());
        Assert.Equal("probe", probe.GetProperty("Id"));
        Assert.Equal("p1", probe.GetProperty("Owner"));
        Assert.Equal(3, probe.GetProperty("Charge"));
        Assert.Equal(new Angle(direction), probe.GetProperty("Direction"));
    }

    private static WebApplicationFactory<HttpFixture> WithFormats(ItemKindDefinitionTestHost host) => host.WithWebHostBuilder(builder =>
        builder.WithTestPackage("test-format", registration =>
        {
            const string turns = "objects.Probe";
            const string angularVelocity = "Plugins.Tests.Format.AngularVelocity";
            var key = GeneratedNames.CommandDependency(typeof(RotateCommand));
            registration.RegisterRuleParameter(new GamePluginRule(turns, value => _ = value.GetProperty("turnSteps").GetInt32()));
            registration.RegisterDependency(angularVelocity, (services, _) =>
                new Angle(services.Resolve<JsonElement>(GamePluginRule.SettingsKey(turns)).GetProperty("turnSteps").GetInt32()));
            registration.RegisterGeneratedCommands(typeof(RotateCommand));
            registration.RegisterGeneratedAdapters([], [new Dependency(typeof(IRotating), nameof(IRotating.AngularVelocity), angularVelocity)]);
            registration.RegisterAction(new GamePluginAction("Rotation", [key], [key]));
        }).ConfigureServices(services => services.AddShared<IGameInputFormatReader, TestXmlGameInputReader>()));

    private static HttpClient Player(WebApplicationFactory<HttpFixture> host, string player)
    {
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AuthenticationTests.Token(player, Match));
        return client;
    }

    private static async Task Rotate(HttpClient player, string format)
    {
        using var order = await player.PostAsync("/messages", Body(format, """
            {"gameId":"format-match","command":"FleetOrder","args":{"id":"probe","action":"Rotation"}}
            """));
        Assert.Equal(HttpStatusCode.Accepted, order.StatusCode);
    }

    private static StringContent Body(string format, string json) => new(Encode(format, json), Encoding.UTF8,
        format == "json" ? "application/json" : "application/x-testxml");

    private static string Encode(string format, string json) => format == "json" ? json :
        TestXmlGameInputReader.Write(new JsonGameInputReader().Read(json));
}
