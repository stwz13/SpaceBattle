using System.Text.Json;
using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class VersionedRulesTests
{
    [Theory]
    [InlineData("""{"schemaVersion":0}""")]
    [InlineData("""{"schemaVersion":1.5}""")]
    [InlineData("""{"schemaVersion":"1"}""")]
    [InlineData("""{"schemaVersion":null}""")]
    [InlineData("""{"schemaVersion":1,"sections":{"missing":{}}}""")]
    [InlineData("""{"schemaVersion":1,"parameters":[]}""")]
    [InlineData("""{"schemaVersion":1,"sections":null}""")]
    [InlineData("""{"schemaVersion":1,"extra":{}}""")]
    public void Invalid_Versioned_Documents_Are_Rejected_By_Both_Readers(string document)
    {
        Assert.Throws<FormatException>(() => GameInputFacade.Default.ReadRules(document));
        Assert.Throws<JsonException>(() => GameRulesJson.Read(JsonSerializer.Deserialize<JsonElement>(document)));
    }

    [Fact]
    public void Legacy_Action_Names_And_Numeric_Precision_Are_Preserved()
    {
        var flat = GameInputFacade.Default.ReadRules("""{"schemaVersion":["Move"]}""");
        Assert.Equal("Move", Assert.Single(flat.Actions["schemaVersion"]));
        var input = GameInputFacade.Default.ReadRules("""{"schemaVersion":1,"parameters":{"size":1e100}}""");
        Assert.Equal("1e100", GameInputCompatibility.ToRules(input).Parameters["size"].GetRawText());
    }

    [Theory]
    [InlineData("""{"schemaVersion":[false]}""", typeof(JsonException))]
    [InlineData("""{"Move":[false]}""", typeof(JsonException))]
    [InlineData("""{"plugins":[42]}""", typeof(FormatException))]
    [InlineData("""{"availableActions":[false]}""", typeof(FormatException))]
    public void Compatibility_Reader_Preserves_The_Error_Type(string document, Type exceptionType)
    {
        var body = JsonSerializer.Deserialize<JsonElement>(document);
        Assert.IsType(exceptionType, Record.Exception(() => GameRulesJson.Read(body)));
    }

    [Fact]
    public void A_New_Schema_Is_Selected_By_Registration_And_Duplicates_Are_Rejected()
    {
        var schema = new Mock<IGameRulesSchema>();
        schema.SetupGet(s => s.Version).Returns(2);
        schema.Setup(s => s.Normalize(It.IsAny<IReadOnlyDictionary<string, object?>>()))
            .Returns(new Dictionary<string, object?> { ["plugins"] = new[] { "new-package" } });
        var facade = new GameInputFacade([new JsonGameInputReader()], [schema.Object], []);
        Assert.Equal("new-package", Assert.Single(facade.ReadRules("""{"schemaVersion":2}""").Plugins));
        Assert.Throws<ArgumentException>(() => new GameInputFacade([], [schema.Object, schema.Object], []));
    }
}
