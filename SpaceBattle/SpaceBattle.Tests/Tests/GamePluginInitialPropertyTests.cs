using System.Text.Json;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class GamePluginInitialPropertyTests
{
    [Fact]
    public void An_Initial_Property_Uses_The_Template_Tag_And_Validates_Its_Advertised_Type()
    {
        var enabled = new GamePluginInitialProperty("Enabled", ["Ship"], RuleParameterSchema.Boolean("Enabled"));
        var mode = new GamePluginInitialProperty("Mode", ["Ship"], RuleParameterSchema.Enum("Mode", new RuleParameterChoice("fast", "Fast")));
        var disabled = JsonSerializer.SerializeToElement(false);
        var fast = JsonSerializer.SerializeToElement("fast");

        Assert.True(enabled.Matches("bool", disabled));
        Assert.False(enabled.Matches("bool", fast));
        Assert.False(Assert.IsType<bool>(enabled.Read(disabled, enabled.Name)));
        Assert.True(mode.Matches("string", fast));
        Assert.False(mode.Matches("string", disabled));
        Assert.Equal("fast", mode.Read(fast, mode.Name));
        Assert.Throws<ArgumentException>(() => mode.Read(JsonSerializer.SerializeToElement("invalid"), mode.Name));
    }

    [Theory]
    [InlineData("Owner")]
    [InlineData("Position")]
    [InlineData("Destroyed")]
    public void A_Server_Managed_Property_Cannot_Be_Declared(string name) => Assert.Throws<ArgumentException>(() =>
        new GamePluginInitialProperty(name, ["Ship"], RuleParameterSchema.Integer(name)));

    [Fact]
    public void A_Declaration_Needs_Kinds_And_A_Serializable_Nonnull_Type()
    {
        Assert.Throws<ArgumentException>(() => new GamePluginInitialProperty("Value", [], RuleParameterSchema.String("Value")));
        Assert.Throws<ArgumentException>(() => new GamePluginInitialProperty("Value", ["Ship"], RuleParameterSchema.Json("Value")));
        Assert.Throws<ArgumentException>(() => new GamePluginInitialProperty("Value", ["Ship"],
            RuleParameterSchema.String("Value") with { Nullable = true }));
    }
}
