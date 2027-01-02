using System.Text.Json;
using SpaceBattle.Lib;
using SpaceBattle.Plugins;

namespace SpaceBattle.Tests;

public sealed class CollisionProgramTests
{
    [Fact]
    public void Different_Owners_Excludes_Allied_Contacts()
    {
        var condition = new DifferentOwnersCondition();
        var first = new TestGameItem();
        var second = new TestGameItem();
        first.SetProperty("Owner", "one");
        second.SetProperty("Owner", "one");
        Assert.False(condition.Matches(first, second));
        second.SetProperty("Owner", "two");
        Assert.True(condition.Matches(first, second));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("1")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"strength\":1,\"extra\":2}")]
    [InlineData("{\"amount\":1}")]
    [InlineData("{\"strength\":true}")]
    [InlineData("{\"strength\":0}")]
    [InlineData("{\"strength\":1.5}")]
    [InlineData("{\"strength\":-1}")]
    public void Invalid_Displacements_Are_Rejected_Before_Contact(string json) =>
        Assert.Throws<ArgumentException>(() => new KnockbackEffect().Create(JsonSerializer.Deserialize<JsonElement>(json)));

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("[{\"match\":{\"first\":{\"kind\":\"A\"},\"second\":{\"kind\":\"B\"}},\"effects\":[]}]")]
    public void Invalid_Rules_Are_Rejected(string json) =>
        Assert.Throws<ArgumentException>(() => CollisionProgram.Read(JsonSerializer.Deserialize<JsonElement>(json)));

    [Fact]
    public void Destruction_Rejects_Parameters_And_Omitted_Strength_Is_One()
    {
        Assert.Throws<ArgumentException>(() => new DestroyEffect().Create(JsonSerializer.SerializeToElement(1)));
        Assert.Throws<ArgumentException>(() => new DestroyEffect().Create(JsonSerializer.SerializeToElement(new { strength = 1 })));
        Assert.NotNull(new DestroyEffect().Create(JsonSerializer.SerializeToElement(new { })));
        var item = new GameItem(new Dictionary<string, object> { ["Position"] = new Vector(2, 0) });
        var a = new MovementSegment(new Vector(2, 0), new Vector(2, 0));
        var b = new MovementSegment(new Vector(1, 0), new Vector(1, 0));
        var contact = new CollisionContext(item, new TestGameItem(), a, b, 0);
        var command = new KnockbackEffect().Create(default)(Moq.Mock.Of<IGamePluginServices>(), contact);
        Assert.Equal(new Vector(2, 0), item.GetProperty("Position"));
        command.Execute();
        Assert.Equal(new Vector(3, 0), item.GetProperty("Position"));
    }

    [Fact]
    public void Displacement_Uses_Contact_Geometry_And_Clamps_Coordinates()
    {
        var centre = new MovementSegment(new Vector(0, 0), new Vector(0, 0));
        var pair = new CollisionContext(new TestGameItem(), new TestGameItem(), centre, centre, 0);
        var position = new Vector(2, 3);
        Assert.Equal(position, Displace(pair, position, 4));
        var above = pair with { FirstPath = new MovementSegment(new Vector(0, 3), new Vector(0, 0)) };
        Assert.Equal(new Vector(2, 8), Displace(above, position, 5));
        var diagonal = pair with { FirstPath = new MovementSegment(new Vector(3, 4), new Vector(0, 0)) };
        Assert.Equal(new Vector(5, 7), Displace(diagonal, position, 5));
        Assert.Equal(new Vector(int.MinValue, -4), Displace(diagonal.Reverse(), new Vector(int.MinValue, 0), 5));
        Assert.Equal(new Vector(int.MaxValue, 4), Displace(diagonal, new Vector(int.MaxValue, 0), 5));
    }

    private static Vector Displace(CollisionContext pair, Vector position, int strength)
    {
        pair.First.SetProperty("Position", position);
        var effect = new KnockbackEffect().Create(JsonSerializer.SerializeToElement(new { strength }));
        var command = effect(Moq.Mock.Of<IGamePluginServices>(), pair);
        Assert.IsType<MoveCommand>(command).Execute();
        return (Vector)pair.First.GetProperty("Position");
    }
}
