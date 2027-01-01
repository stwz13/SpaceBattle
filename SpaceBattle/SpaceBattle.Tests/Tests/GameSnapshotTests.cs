using System.Text.Json;
using System.Text.Json.Nodes;
using App;
using App.Scopes;
using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public class GameSnapshotTests
{
    private readonly List<string> _echoed = [];

    public GameSnapshotTests()
    {
        new InitCommand().Execute();
        Ioc.Resolve<App.ICommand>("IoC.Scope.Current.Set", Ioc.Resolve<object>("IoC.Scope.Create")).Execute();
        new RegisterIoCDependencyGameWorldFactory(new GameWorldFactory()).Execute();
        new RegisterIoCDependencyGameItemFactory().Execute();
        new RegisterIoCDependencyGameQuantum(TimeSpan.FromHours(1)).Execute();
        new RegisterIoCDependencyGame().Execute();
        new RegisterIoCDependencyGameSnapshot().Execute();
        Register(SerializationDependencies.Schema("Ship"), _ => new[] { "Position", "Angle", "Fuel", "Name" }.AsEnumerable());
        Register(MessageDependencies.CommandKey("Echo"), args => new DelegateStep(() =>
            _echoed.Add(((IMessage)args[0]).Args.GetProperty("text").GetString()!)));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    public void Restore_rejects_fields_without_a_type_before_constructing_the_game(string field)
    {
        var payload = JsonSerializer.Serialize(new
        {
            gameId = "bad",
            items = new[] { new { id = "s", kind = "Ship", properties = new { Fuel = JsonNode.Parse(field) } } },
            commands = Array.Empty<object>()
        });
        var error = Assert.Throws<FormatException>(() => Ioc.Resolve<IGame>(SerializationDependencies.Restore, payload));
        Assert.Contains("Unknown serialized value type", error.Message);
    }

    [Fact]
    public void Restore_rejects_extensions_for_a_game_without_a_scope()
    {
        Ioc.Resolve<App.ICommand>("IoC.Scope.Current.Set", Ioc.Resolve<object>("IoC.Scope.Create")).Execute();
        var game = new Mock<IGame>(MockBehavior.Strict);
        Register(GameDependencies.Create, _ => game.Object);
        const string payload = """{"gameId":"plain","items":[],"commands":[],"extensions":{}}""";
        var error = Assert.Throws<FormatException>(() => Ioc.Resolve<IGame>(SerializationDependencies.Restore, payload));
        Assert.Contains("scope", error.Message);
        game.VerifyNoOtherCalls();
    }

    [Fact]
    public void A_deployment_without_built_in_items_can_start_with_an_empty_catalog()
    {
        new RegisterIoCDependencyItemKindDefinitions(null, new Dictionary<string, string[]>())
        {
            BuiltInDirectory = Path.Combine(AppContext.BaseDirectory, Guid.NewGuid().ToString("N"))
        }.Execute();
        Assert.Null(Ioc.Resolve<IItemKindDefinitions>(ItemDependencies.KindDefinitions).Find("Ship"));
    }

    [Fact]
    public void Built_in_catalog_is_loaded_without_a_custom_directory()
    {
        var directory = Directory.CreateTempSubdirectory("battle-kinds-");
        var file = Path.Combine(directory.FullName, "Scout.json");
        try
        {
            File.WriteAllText(file, """{"Fuel":{"required":true,"snapshot":true}}""");
            new RegisterIoCDependencyItemKindDefinitions(null, new Dictionary<string, string[]>())
            {
                BuiltInDirectory = directory.FullName
            }.Execute();
            var kinds = Ioc.Resolve<IItemKindDefinitions>(ItemDependencies.KindDefinitions);
            Assert.Equal("Fuel", Assert.Single(kinds.Find("Scout")!.SnapshotProperties));
        }
        finally
        {
            File.Delete(file);
            directory.Delete();
        }
    }

    private static void Register(string key, Func<object[], object> strategy) =>
        Ioc.Resolve<App.ICommand>("IoC.Register", key, strategy).Execute();

    private static IGame Create(string id) => Ioc.Resolve<IGame>(GameDependencies.Create, id);

    private static string Snapshot(IGame game)
    {
        string? json = null;
        game.Post(Ioc.Resolve<global::Platform.Runtime.ICommand>(SerializationDependencies.Snapshot, game, (Action<string>)(text => json = text)));
        game.Execute();
        return json!;
    }

    private static Message Echo(string game, string text) =>
        new(game, "Echo", JsonSerializer.SerializeToElement(new { text }));

    private static IGameItem Ship(string id) => Ioc.Resolve<IGameItemFactory>(GameItemFactoryDependencies.Factory).Create(
    [
        KeyValuePair.Create("Id", (object)id),
        KeyValuePair.Create("Kind", (object)"Ship"),
        KeyValuePair.Create("Position", (object)new Vector(1, -2)),
        KeyValuePair.Create("Angle", (object)new Angle(3)),
        KeyValuePair.Create("Fuel", (object)42L),
        KeyValuePair.Create("Name", (object)"Дракон"),
        KeyValuePair.Create("Secret", (object)"not in schema"),
    ]);

    private static void Fill(IGame game, params string[] ids) => game.Post(new DelegateStep(() =>
        ids.ToList().ForEach(id => Ioc.Resolve<IGameWorld>(GameWorldDependencies.Context).Storage.Add(id, Ship(id)))));

    [Fact]
    public void Scoped_serializer_handles_both_snapshot_and_restore_without_replacing_the_parent()
    {
        var original = Ioc.Resolve<IItemSerializer>(SerializationDependencies.ItemSerializer);
        var custom = new Mock<IItemSerializer>(MockBehavior.Strict);
        custom.Setup(x => x.Write(It.IsAny<IGameItem>())).Returns((IGameItem item) =>
        {
            var node = original.Write(item);
            node["properties"]!["Name"]!["value"] = "encoded";
            return node;
        });
        custom.Setup(x => x.Read(It.IsAny<JsonObject>())).Returns((JsonObject node) =>
        {
            Assert.Equal("encoded", node["properties"]!["Name"]!["value"]!.GetValue<string>());
            node["properties"]!["Name"]!["value"] = "decoded";
            return original.Read(node);
        });
        using (new GameScope(Ioc.Resolve<object>("IoC.Scope.Create")).Enter())
        {
            Register(SerializationDependencies.ItemSerializer, _ => custom.Object);
            new RegisterIoCDependencyItemSerializer().Execute();
            var game = Create("Battle");
            Fill(game, "s1");
            game.Execute();
            var restored = Ioc.Resolve<IGame>(SerializationDependencies.Restore, Snapshot(game));
            object? name = null;
            restored.Post(new DelegateStep(() => name = Ioc.Resolve<IGameWorld>(GameWorldDependencies.Context)
                .Storage.Get("s1").GetProperty("Name")));
            restored.Execute();
            Assert.Equal("decoded", name);
            custom.Verify(x => x.Write(It.IsAny<IGameItem>()), Times.Once);
            custom.Verify(x => x.Read(It.IsAny<JsonObject>()), Times.Once);
        }
        Assert.IsType<ItemSerializer>(Ioc.Resolve<IItemSerializer>(SerializationDependencies.ItemSerializer));
    }

    [Fact]
    public void Default_serializer_uses_scoped_schema_and_rejects_unexpected_arguments()
    {
        Assert.Throws<ArgumentException>(() => Ioc.Resolve<IItemSerializer>(SerializationDependencies.ItemSerializer, 1));
        using var entered = new GameScope(Ioc.Resolve<object>("IoC.Scope.Create")).Enter();
        var schema = new Mock<IItemSchema>();
        schema.Setup(s => s.PropertiesOf("Ship")).Returns(new[] { "Name" });
        Register(SerializationDependencies.ItemSchema, _ => schema.Object);
        var serializer = Ioc.Resolve<IItemSerializer>(SerializationDependencies.ItemSerializer);
        Assert.Equal("Name", Assert.Single(serializer.Write(Ship("s"))["properties"]!.AsObject()).Key);
    }

    [Fact]
    public void Snapshot_Contains_Id_Kind_And_Only_Scheme_Properties_Of_Every_Item()
    {
        var game = Create("Battle");
        Fill(game, "s1");
        game.Execute();

        var root = JsonNode.Parse(Snapshot(game))!;

        Assert.Equal("Battle", root["gameId"]!.GetValue<string>());
        var item = Assert.Single(root["items"]!.AsArray())!;
        Assert.Equal("s1", item["id"]!.GetValue<string>());
        Assert.Equal("Ship", item["kind"]!.GetValue<string>());
        Assert.Equal(["Position", "Angle", "Fuel", "Name"], item["properties"]!.AsObject().Select(p => p.Key));
        Assert.Empty(root["commands"]!.AsArray());
    }

    [Fact]
    public void Restore_Recreates_Items_With_Equal_Values_In_A_New_Game()
    {
        var game = Create("Battle");
        Fill(game, "s1", "s2");
        game.Execute();

        var restored = Ioc.Resolve<IGame>(SerializationDependencies.Restore, Snapshot(game));
        restored.Execute();
        string? seen = null;
        restored.Post(new DelegateStep(() =>
        {
            var storage = Ioc.Resolve<IGameWorld>(GameWorldDependencies.Context).Storage;
            var ship = storage.Get("s2");
            seen = string.Join("|", storage.GetSnapshot().Count, ship.GetProperty("Id"), ship.GetProperty("Kind"),
                string.Join(",", ((Vector)ship.GetProperty("Position")).Coordinates), ((Angle)ship.GetProperty("Angle")).Numerator,
                ship.GetProperty("Fuel"), ship.GetProperty("Name"));
        }));
        restored.Execute();

        Assert.Equal("Battle", restored.Id);
        Assert.Equal("2|s2|Ship|1,-2|3|42|Дракон", seen);
    }

    [Fact]
    public void Snapshot_Can_Still_Be_Constructed_With_The_Original_Serializer()
    {
        var game = Create("Battle");
        var serializer = new CommandJsonSerializer([new MessageCommandSerializer(new IoCMessageInterpreter())]);
        var json = string.Empty;
        game.Post(new SnapshotGameCommand(game, () => Ioc.Resolve<IGameWorld>(GameWorldDependencies.Context).Storage,
            Mock.Of<IItemSerializer>(), serializer, text => json = text));
        game.Post(new InterpretMessageCommand(new IoCMessageInterpreter(), Echo("Battle", "pending")));
        game.Execute();

        var record = Assert.Single(JsonNode.Parse(json)!["commands"]!.AsArray());
        var restored = Assert.IsAssignableFrom<IMessageCommand>(serializer.Read(record!.AsObject()));
        Assert.Equal("Echo", restored.Message.Command);
    }

    [Fact]
    public void Pending_Messages_Are_Saved_In_Order_And_Run_After_Restore()
    {
        var game = Create("Battle");
        var interpreter = new IoCMessageInterpreter();
        var json = string.Empty;
        game.Post(Ioc.Resolve<global::Platform.Runtime.ICommand>(SerializationDependencies.Snapshot, game, (Action<string>)(text => json = text)));
        game.Post(new InterpretMessageCommand(interpreter, Echo("Battle", "first")));
        game.Post(new InterpretMessageCommand(interpreter, Echo("Battle", "second")));
        game.Execute();
        _echoed.Clear();

        var restored = Ioc.Resolve<IGame>(SerializationDependencies.Restore, json);
        Assert.Equal(3, restored.Pending.Count);
        restored.Execute();

        Assert.Equal(["first", "second"], _echoed);
    }

    [Fact]
    public void Snapshot_Of_A_Game_With_A_Foreign_Command_In_The_Queue_Fails()
    {
        var game = Create("Battle");
        var json = string.Empty;
        game.Post(Ioc.Resolve<global::Platform.Runtime.ICommand>(SerializationDependencies.Snapshot, game, (Action<string>)(text => json = text)));
        game.Post(new DelegateStep(() => { }));

        var error = Assert.Throws<InvalidOperationException>(game.Execute);

        Assert.Contains("DelegateStep", error.Message);
        Assert.Empty(json);
    }

    [Fact]
    public void Snapshot_Fails_For_An_Item_With_An_Unsupported_Value()
    {
        var game = Create("Battle");
        game.Post(new DelegateStep(() => Ioc.Resolve<IGameWorld>(GameWorldDependencies.Context).Storage.Add("s1",
            Ioc.Resolve<IGameItemFactory>(GameItemFactoryDependencies.Factory).Create(
            [
                KeyValuePair.Create("Id", (object)"s1"),
                KeyValuePair.Create("Kind", (object)"Ship"),
                KeyValuePair.Create("Position", (object)new object()),
                KeyValuePair.Create("Angle", (object)new Angle(1)),
                KeyValuePair.Create("Fuel", (object)1),
                KeyValuePair.Create("Name", (object)"x"),
            ]))));
        game.Execute();

        Assert.Throws<NotSupportedException>(() => Snapshot(game));
    }

    [Fact]
    public void Registrations_Check_Their_Arguments()
    {
        Assert.Throws<ArgumentException>(() => Ioc.Resolve<IValueCodec>(SerializationDependencies.Codec, "x"));
        Assert.Throws<ArgumentException>(() => Ioc.Resolve<global::Platform.Runtime.ICommand>(SerializationDependencies.Snapshot, "x"));
        Assert.Throws<ArgumentException>(() => Ioc.Resolve<IGame>(SerializationDependencies.Restore));
    }

    [Fact]
    public void Codec_Round_Trips_All_Supported_Values_And_Rejects_Unknown_Data()
    {
        var codec = Ioc.Resolve<IValueCodec>(SerializationDependencies.Codec);
        object[] values = [7, 8L, 1.5, true, "text", new Angle(5), new Vector(3, 4, 5)];

        Assert.Equal(values, values.Select(value => codec.Decode(codec.Encode(value))));
        Assert.Throws<FormatException>(() => codec.Decode(JsonNode.Parse("""{"type":"alien","value":1}""")!));
        Assert.Throws<FormatException>(() => codec.Decode(JsonNode.Parse("""{"type":"int"}""")!));
        Assert.Throws<FormatException>(() => codec.Decode(JsonNode.Parse("""{"value":1}""")!));
        Assert.Throws<NotSupportedException>(() => codec.Encode(new object()));
        Assert.Throws<ArgumentNullException>(() => codec.Encode(null!));
        Assert.Throws<ArgumentNullException>(() => codec.Decode(null!));
    }

    [Fact]
    public void A_Value_Type_Registered_Outside_Is_Saved_And_Restored()
    {
        new RegisterIoCDependencyValueType<Guid>("guid", value => JsonValue.Create(value.ToString()), node => Guid.Parse(node.GetValue<string>())).Execute();
        var codec = Ioc.Resolve<IValueCodec>(SerializationDependencies.Codec);
        var id = Guid.NewGuid();

        var json = codec.Encode(id);

        Assert.Equal("guid", json["type"]!.GetValue<string>());
        Assert.Equal(id, codec.Decode(json));
    }

    [Fact]
    public void Registering_The_Same_Type_Or_Tag_Twice_Fails_And_Keeps_The_Old_Registration()
    {
        var codec = Ioc.Resolve<IValueCodec>(SerializationDependencies.Codec);
        var registry = Ioc.Resolve<IValueCodecRegistry>(SerializationDependencies.CodecRegistry);

        Assert.Throws<InvalidOperationException>(() => registry.Register<int>("number", value => JsonValue.Create(value), node => node.GetValue<int>()));
        Assert.Throws<InvalidOperationException>(() => registry.Register<short>("int", value => JsonValue.Create(value), node => node.GetValue<short>()));
        Assert.Throws<NotSupportedException>(() => codec.Encode((short)1));
        Assert.Equal(5, codec.Decode(codec.Encode(5)));
        Assert.Throws<ArgumentException>(() => registry.Register<Guid>(" ", _ => JsonValue.Create(1), _ => Guid.Empty));
        Assert.Throws<ArgumentNullException>(() => registry.Register<Guid>("g", null!, _ => Guid.Empty));
        Assert.Throws<ArgumentNullException>(() => registry.Register<Guid>("g", _ => JsonValue.Create(1), null!));
    }

    private sealed class Ping : global::Platform.Runtime.ICommand
    {
        public static int Executed;

        public void Execute() => Executed++;
    }

    private sealed class PingSerializer : ICommandSerializer
    {
        public string Tag => "ping";

        public bool Handles(global::Platform.Runtime.ICommand command) => command is Ping;

        public JsonObject Write(global::Platform.Runtime.ICommand command) => new();

        public global::Platform.Runtime.ICommand Read(JsonObject node) => new Ping();
    }

    [Fact]
    public void A_Command_Serializer_Registered_Outside_Lets_Other_Commands_Be_Saved_And_Restored()
    {
        Ioc.Resolve<ICollection<ICommandSerializer>>(SerializationDependencies.CommandSerializers).Add(new PingSerializer());
        Ping.Executed = 0;
        var game = Create("Battle");
        var json = string.Empty;
        game.Post(Ioc.Resolve<global::Platform.Runtime.ICommand>(SerializationDependencies.Snapshot, game, (Action<string>)(text => json = text)));
        game.Post(new Ping());
        game.Execute();
        Ping.Executed = 0;

        Ioc.Resolve<IGame>(SerializationDependencies.Restore, json).Execute();

        Assert.Equal(1, Ping.Executed);
    }

    [Fact]
    public void Snapshot_Accepts_An_Alternate_Message_Command_And_Skips_A_Transient_Command()
    {
        var game = Create("Battle");
        var executed = new Mock<ITransientGameCommand>();
        var message = new Mock<IMessageCommand>();
        message.SetupGet(command => command.Message).Returns(Echo("Battle", "restored"));
        message.Setup(command => command.Execute()).Callback(() => _echoed.Add("original"));
        game.Post(Ioc.Resolve<global::Platform.Runtime.ICommand>(SerializationDependencies.Snapshot, game,
            (Action<string>)(snapshot => Ioc.Resolve<IGame>(SerializationDependencies.Restore, snapshot).Execute())));
        game.Post(executed.Object);
        game.Post(message.Object);

        game.Execute();

        Assert.Equal(new[] { "restored", "original" }, _echoed);
        executed.Verify(command => command.Execute(), Times.Once);
    }

    [Fact]
    public void Command_Serializer_Rejects_Unknown_Tags_And_Bad_Arguments()
    {
        var serializer = new CommandJsonSerializer([new MessageCommandSerializer(new IoCMessageInterpreter())]);
        var message = new MessageCommandSerializer(new IoCMessageInterpreter());

        Assert.Throws<FormatException>(() => serializer.Read(new JsonObject { ["type"] = "alien" }));
        Assert.Throws<FormatException>(() => serializer.Read(new JsonObject()));
        Assert.Throws<ArgumentException>(() => message.Write(new DelegateStep(() => { })));
        Assert.Throws<ArgumentNullException>(() => serializer.Write(null!));
        Assert.Throws<ArgumentNullException>(() => serializer.Read(null!));
        Assert.Throws<ArgumentNullException>(() => new CommandJsonSerializer(null!));
        Assert.Throws<ArgumentNullException>(() => new MessageCommandSerializer(null!));
    }

    [Fact]
    public void Item_Serializer_And_Commands_Check_Their_Arguments()
    {
        var codec = new JsonValueCodec();
        var schema = new IoCItemSchema();
        var items = new ItemSerializer(codec, schema);

        Assert.Throws<ArgumentNullException>(() => new ItemSerializer(null!, schema));
        Assert.Throws<ArgumentNullException>(() => new ItemSerializer(codec, null!));
        Assert.Throws<ArgumentNullException>(() => items.Write(null!));
        Assert.Throws<ArgumentNullException>(() => items.Read(null!));
        Assert.Throws<ArgumentException>(() => schema.PropertiesOf(" "));
        Assert.Throws<ArgumentNullException>(() => new RestoreItemsCommand(null!, () => null!, items, new GameItemFactory()));
        Assert.Throws<ArgumentNullException>(() => new RestoreItemsCommand([], null!, items, new GameItemFactory()));
        Assert.Throws<ArgumentNullException>(() => new RestoreItemsCommand([], () => null!, null!, new GameItemFactory()));
        Assert.Throws<ArgumentNullException>(() => new RestoreItemsCommand([], () => null!, items, null!));
        Assert.Throws<ArgumentException>(() => Ioc.Resolve<ICollection<ICommandSerializer>>(SerializationDependencies.CommandSerializers, 1));
        Assert.Throws<ArgumentException>(() => Ioc.Resolve<IValueCodecRegistry>(SerializationDependencies.CodecRegistry, 1));
    }

    [Fact]
    public void Game_And_Queue_Expose_Pending_Commands_Without_Consuming_Them()
    {
        var queue = new GameQueue();
        var command = new DelegateStep(() => { });
        queue.Enqueue(command);

        Assert.Same(command, Assert.Single(queue.Pending));
        Assert.True(queue.HasCommands);
    }
}
