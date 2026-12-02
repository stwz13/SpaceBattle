using System.Text.Json.Nodes;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class StartingFleetCatalogTests
{
    [Theory]
    [InlineData("overlap")]
    [InlineData("reserved")]
    [InlineData("range")]
    [InlineData("incompatible")]
    [InlineData("unregistered-type")]
    [InlineData("missing-value")]
    public async Task Invalid_Catalog_Cannot_Be_Used_To_Create_A_Fleet(string problem)
    {
        var path = Path.GetTempFileName();
        try
        {
            var catalog = JsonNode.Parse(await File.ReadAllTextAsync(StartingFleetCatalog.DefaultPath))!.AsObject();
            var templates = catalog["templates"]!.AsObject();
            var fighter = templates["fighter"]!.AsObject();
            switch (problem)
            {
                case "overlap": catalog["spawns"]![1]!["x"] = catalog["spawns"]![0]!["x"]!.DeepClone(); break;
                case "reserved": fighter["properties"]!["Owner"] = "p1"; break;
                case "range": fighter["adjustable"]!["Ammo"]!["max"] = 1; break;
                case "unregistered-type": fighter["properties"]!["Ammo"]!["type"] = "unsupported"; break;
                case "missing-value": fighter["properties"]!["Ammo"]!.AsObject().Remove("value"); break;
                case "incompatible":
                    var copy = fighter.DeepClone();
                    copy["properties"]!.AsObject().Remove("Health");
                    templates["another-fighter"] = copy;
                    break;
            }
            await File.WriteAllTextAsync(path, catalog.ToJsonString());
            Assert.Throws<ArgumentException>(() => StartingFleetCatalog.Load(path, ["Ship", "Tanker"]));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Value_Type_Catalog_Is_Required_For_Explicit_Composition() =>
        Assert.Throws<ArgumentNullException>("valueTypes", () =>
            StartingFleetCatalog.Load(StartingFleetCatalog.DefaultPath, ["Ship"], GameInputFacade.Default, null!));
}
