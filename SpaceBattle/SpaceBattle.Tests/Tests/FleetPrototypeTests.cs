using System.Text.Json;
using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class FleetPrototypeTests
{
    [Fact]
    public void New_Kind_Receives_Independent_Properties_And_Server_Ownership()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, File.ReadAllText(StartingFleetCatalog.DefaultPath).Replace("Ship", "Probe"));
            var planner = new StartingFleetPlanner(StartingFleetCatalog.Load(path, ["Probe"]), new FleetPrototypeFactory());
            var rules = JsonSerializer.SerializeToElement(new { fleets = new { a = new[] { "fighter" }, b = new[] { "fighter" } } });
            var codec = new Mock<IValueCodec> { DefaultValue = DefaultValue.Empty };
            codec.SetReturnsDefault<object>(1);
            var fleet = planner.Build(rules, ["a", "b"], codec.Object);
            Assert.All(fleet, item => Assert.Equal("Probe", item.Kind));
            Assert.NotSame(fleet[0].Properties, fleet[1].Properties);
            Assert.Equal("a", fleet[0].Properties["Owner"]);
            Assert.Equal("b", fleet[1].Properties["Owner"]);
            Assert.NotEqual(fleet[0].Id, fleet[1].Id);
        }
        finally { File.Delete(path); }
    }
}
