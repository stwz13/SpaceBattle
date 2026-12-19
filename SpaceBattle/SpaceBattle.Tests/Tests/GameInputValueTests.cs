using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class GameInputValueTests
{
    [Fact]
    public void Json_Reader_Preserves_Nested_Values_And_The_Original_Number_Text()
    {
        var item = GameInputFacade.Default.ReadItem("""
            {"id":"s1","kind":"Ship","properties":{"values":["laser",1.20e+03,true,false,null,{"nested":17}]}}
            """);

        var values = Assert.IsAssignableFrom<IReadOnlyList<object?>>(item.Properties["values"]);
        Assert.Collection(values,
            value => Assert.Equal("laser", value),
            value => Assert.Equal(new GameInputNumber("1.20e+03"), value),
            value => Assert.True(Assert.IsType<bool>(value)),
            value => Assert.False(Assert.IsType<bool>(value)),
            value => Assert.Null(value),
            value => Assert.Equal(new GameInputNumber("17"),
                Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(value)["nested"]));
    }

    [Theory]
    [InlineData("[]", "The input document must be an object.")]
    [InlineData("null", "The input document must be an object.")]
    [InlineData("""{"nested":{"id":"a","id":"b"}}""", "Invalid JSON game input.")]
    [InlineData("""{"id":""", "Invalid JSON game input.")]
    public void Document_Reader_Rejects_Non_Object_And_Malformed_Documents(string content, string message)
    {
        Assert.Equal(message, Assert.Throws<FormatException>(() => GameInputFacade.Default.ReadDocument(content)).Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData(",\"extensions\":null")]
    public void Snapshot_Without_Extension_Data_Has_Null_Extensions(string extensionField)
    {
        var snapshot = GameInputFacade.Default.ReadSnapshot(
            "{\"gameId\":\"match\",\"items\":[],\"commands\":[]" + extensionField + "}");

        Assert.Equal("match", snapshot.GameId);
        Assert.Null(snapshot.Extensions);
    }

    [Fact]
    public void Snapshot_Extension_Object_Is_Read_And_An_Array_Is_Rejected()
    {
        var snapshot = GameInputFacade.Default.ReadSnapshot(
            """{"gameId":"match","items":[],"commands":[],"extensions":{"stats":true}}""");
        Assert.True(Assert.IsType<bool>(snapshot.Extensions!["stats"]));

        var error = Assert.Throws<FormatException>(() => GameInputFacade.Default.ReadSnapshot(
            """{"gameId":"match","items":[],"commands":[],"extensions":[]}"""));
        Assert.Equal("Snapshot 'extensions' must be an object.", error.Message);
    }

    [Fact]
    public void Alternate_Reader_Can_Supply_A_Native_Integer_For_A_Kind_Field()
    {
        var reader = new Mock<IGameInputFormatReader>();
        reader.SetupGet(value => value.Format).Returns("alternate");
        reader.Setup(value => value.Read("example")).Returns(new Dictionary<string, object?>
        {
            ["Fuel"] = new Dictionary<string, object?> { ["MINIMUM"] = -2, ["required"] = true }
        });
        var input = new GameInputFacade([reader.Object]);

        Assert.Equal(new ItemFieldInput(null, true, false, -2), input.ReadItemKind("example", "ALTERNATE")["Fuel"]);
    }

    [Theory]
    [InlineData("\"2\"")]
    [InlineData("2147483648")]
    [InlineData("2e0")]
    public void Kind_Field_Rejects_Values_Outside_The_Json_Int32_Contract(string value)
    {
        var error = Assert.Throws<FormatException>(() => GameInputFacade.Default.ReadItemKind(
            "{\"Fuel\":{\"minimum\":" + value + "}}"));

        Assert.Equal("'minimum' must be an integer.", error.Message);
    }
}
