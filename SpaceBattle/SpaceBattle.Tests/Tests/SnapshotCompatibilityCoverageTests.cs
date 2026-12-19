using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using App;
using App.Scopes;
using Moq;
using SpaceBattle.Lib;
using Command = Platform.Runtime.ICommand;

namespace SpaceBattle.Tests;

public sealed class SnapshotCompatibilityCoverageTests
{
    [Fact]
    public void The_Public_Item_Restore_Contract_Recreates_The_Serialized_Properties()
    {
        var codec = new JsonValueCodec();
        codec.Register<int>("int", value => JsonValue.Create(value), node => node.GetValue<int>());
        var schema = Mock.Of<IItemSchema>(value => value.PropertiesOf("Ship") == new[] { "Fuel", "Unknown?" });
        var serializer = new ItemSerializer(codec, schema);
        var item = new GameItem(new Dictionary<string, object> { ["Id"] = "s", ["Kind"] = "Ship", ["Fuel"] = 12 });
        var storage = new GameItemStorage();

        new RestoreItemsCommand(new JsonArray(serializer.Write(item)), () => storage, serializer, new GameItemFactory()).Execute();

        var restored = storage.Get("s");
        Assert.Equal("Ship", restored.GetProperty("Kind"));
        Assert.Equal(12, restored.GetProperty("Fuel"));
        Assert.Throws<KeyNotFoundException>(() => restored.GetProperty("Unknown"));
        Assert.Throws<ArgumentNullException>("node", () => serializer.Read(null!));
    }

    [Fact]
    public void Legacy_Message_Snapshots_Retain_The_Authenticated_Player()
    {
        var interpreter = new Mock<IMessageInterpreter>(MockBehavior.Strict);
        var serializer = new MessageCommandSerializer(interpreter.Object);
        var message = new AuthenticatedMessage(RuntimeFixture.Message("demo", 42), "pilot");
        interpreter.Setup(value => value.Interpret(It.Is<IMessage>(value => value is IAuthenticatedMessage
            && value.GameId == "demo" && value.Args.GetInt32() == 42)))
            .Returns(new CallbackCommand(() => { }));

        var encoded = serializer.Write(new InterpretMessageCommand(interpreter.Object, message));
        var command = serializer.Read(encoded);
        command.Execute();

        var decoded = Assert.IsAssignableFrom<IAuthenticatedMessage>(Assert.IsAssignableFrom<IMessageCommand>(command).Message);
        Assert.Equal("pilot", decoded.PlayerId);
        Assert.Throws<ArgumentException>("command", () => serializer.Write(new CallbackCommand(() => { })));
        interpreter.VerifyAll();
    }

    [Fact]
    public void Snapshot_Section_Strategy_Requires_Exactly_One_Json_Node()
    {
        new InitCommand().Execute();
        using var scope = new GameScope(Ioc.Resolve<object>("IoC.Scope.Create")).Enter();
        int? restored = null;
        RegisterIoCDependencyGameSnapshotExtension.RegisterRestore("probe", node =>
            new CallbackCommand(() => restored = node.GetValue<int>()));

        const string key = "Serialization.RestoreExtension.probe";
        Assert.Throws<FormatException>(() => Ioc.Resolve<Command>(key));
        Assert.Throws<FormatException>(() => Ioc.Resolve<Command>(key, "not a JSON node"));
        Assert.Throws<FormatException>(() => Ioc.Resolve<Command>(key, JsonValue.Create(3)!, JsonValue.Create(4)!));
        Ioc.Resolve<Command>(key, JsonValue.Create(7)!).Execute();
        Assert.Equal(7, restored);
    }

    [Fact]
    public void Json_Converter_Preserves_The_Original_Numeric_Representation()
    {
        var converter = Assert.IsAssignableFrom<JsonConverter<GameInputNumber>>(
            ExtensionDependencyBranchTests.CreateLib("GameInputNumberJsonConverter", []));
        var options = new JsonSerializerOptions();
        options.Converters.Add(converter);
        const string raw = "9.875000000001e-12";

        var number = Assert.IsType<GameInputNumber>(JsonSerializer.Deserialize<GameInputNumber>(raw, options));

        Assert.Equal(raw, number.Text);
        Assert.Equal(raw, JsonSerializer.Serialize(number, options));
    }

    [Fact]
    public void Null_Batch_Is_Rejected_And_A_Failed_Replacement_Cleans_Up_Its_Temporary_File()
    {
        var directory = Directory.CreateTempSubdirectory("SpaceBattle-Snapshots-");
        try
        {
            var corrupt = Path.Combine(directory.FullName, "corrupt.json");
            File.WriteAllText(corrupt, "null");
            var store = new FileSnapshotStore(corrupt, new object());
            Assert.Throws<FormatException>(() => _ = store.GameIds);

            var blocked = directory.CreateSubdirectory("blocked");
            store = new FileSnapshotStore(blocked.FullName, new object());
            var error = Record.Exception(() => store.SaveAll(new Dictionary<string, string> { ["demo"] = "{}" }));
            Assert.True(error is IOException or UnauthorizedAccessException, error?.ToString());
            Assert.Empty(directory.GetFiles("*.tmp"));
        }
        finally { directory.Delete(recursive: true); }
    }
}
