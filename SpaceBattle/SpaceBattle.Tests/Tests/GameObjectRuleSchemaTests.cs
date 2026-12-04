using App;
using System.Text.Json;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class GameObjectRuleSchemaTests
{
    [Theory]
    [InlineData("null")]
    [InlineData("""{"turn":{"view":"Unknown","property":"AngularVelocity","type":"angleSteps"}}""")]
    [InlineData("""{"turn":{"view":"SpaceBattle.Lib.IRotating","property":"AngularVelocity","type":"integer"}}""")]
    [InlineData("""
        {
          "turn":{"view":"SpaceBattle.Lib.IRotating","property":"AngularVelocity","type":"angleSteps"},
          "rotation":{"view":"SpaceBattle.Lib.IRotating","property":"AngularVelocity","type":"angleSteps"}
        }
        """)]
    public void Invalid_Schema_Is_Rejected_Before_The_Game_Starts(string json)
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, json);
            Assert.Throws<FormatException>(() => GameObjectRuleSchema.Load(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Proposals_Cannot_Define_The_Same_Object_Property_Twice()
    {
        IGameObjectRuleSchema schema = GameObjectRuleSchema.Load(GameObjectRuleSchema.DefaultPath);
        using var settings = JsonDocument.Parse("""{"turnSteps":2,"turnSteps":3}""");

        var error = Assert.Throws<ArgumentException>(() => schema.Validate("objects.Ship", settings.RootElement));

        Assert.Contains("Duplicate object rule field", error.Message);
    }

    [Fact]
    public async Task Configured_Adapters_Validate_Their_Input_And_Fall_Back_For_Other_Object_Kinds()
    {
        await using var fixture = new RuntimeFixture(1);
        var rotation = typeof(IRotating).GetProperty(nameof(IRotating.AngularVelocity))!;
        var dependency = GeneratedNames.PropertyDependency(typeof(IRotating), rotation);
        using (fixture.Scope.Enter()) RuntimeFixture.Register(dependency, args => ((IGameItem)args[0]).GetProperty("AngularVelocity"));
        var host = fixture.Runtime.Start("demo");
        IGameObjectRuleSchema schema = GameObjectRuleSchema.Load(GameObjectRuleSchema.DefaultPath);
        using var settings = JsonDocument.Parse("""{"turnSteps":2}""");

        await host.Enqueue(() =>
        {
            new RegisterIoCDependencyGameActionRules(new GameActionRules(new Dictionary<string, string[]>())).Execute();
            schema.Install("objects.Ship", settings.RootElement);
            var ship = new GameItem(new Dictionary<string, object> { ["Kind"] = "Ship" });
            var probe = new GameItem(new Dictionary<string, object> { ["Kind"] = "Probe", ["AngularVelocity"] = new Angle(7) });
            var legacy = new GameItem(new Dictionary<string, object> { ["Kind"] = 42, ["AngularVelocity"] = new Angle(11) });

            Assert.Equal(2, Ioc.Resolve<Angle>(dependency, ship).Numerator);
            Assert.Equal(7, Ioc.Resolve<Angle>(dependency, probe).Numerator);
            Assert.Equal(new Angle(11), Ioc.Resolve<Angle>(dependency, legacy));
            Assert.Throws<ArgumentException>(() => Ioc.Resolve<object>(dependency));
            Assert.Throws<ArgumentException>(() => Ioc.Resolve<object>(dependency, "wrong"));
            Assert.Throws<ArgumentException>(() => Ioc.Resolve<object>(dependency, ship, probe));
        }).WaitAsync(TimeSpan.FromSeconds(10));
    }
}
