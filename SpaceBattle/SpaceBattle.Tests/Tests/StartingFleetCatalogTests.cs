using System.Text.Json;
using System.Text.Json.Nodes;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class StartingFleetCatalogTests
{
    [Theory]
    [InlineData("overlap")]
    [InlineData("empty-size")]
    [InlineData("missing-spawn")]
    [InlineData("zero-step")]
    [InlineData("out-of-bounds-spawn")]
    [InlineData("no-templates")]
    [InlineData("unnamed-template")]
    [InlineData("blank-kind")]
    [InlineData("empty-properties")]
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
                case "empty-size": catalog["maxSize"] = 0; break;
                case "missing-spawn": catalog["spawns"]![1] = null; break;
                case "zero-step": catalog["spawns"]![0]!["step"] = 0; break;
                case "out-of-bounds-spawn":
                    catalog["spawns"]![0]!["y"] = int.MaxValue;
                    catalog["spawns"]![0]!["step"] = 1;
                    break;
                case "no-templates": templates.Clear(); break;
                case "unnamed-template": templates[" "] = fighter.DeepClone(); break;
                case "blank-kind": fighter["kind"] = " "; break;
                case "empty-properties": fighter["properties"] = null; break;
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

    [Fact]
    public void A_Selected_Template_Cannot_Have_A_Null_Initial_Property_Map()
    {
        var catalog = StartingFleetCatalog.Load(StartingFleetCatalog.DefaultPath, ["Ship", "Tanker"]);
        using var proposal = JsonDocument.Parse("""
            {"fleets":{"first":["fighter"],"second":["fighter"]},"initial":{"fighter":null}}
            """);

        Assert.Throws<ArgumentException>(() => new StartingFleetParameter(catalog).Validate(proposal.RootElement));
    }

    [Fact]
    public async Task Templates_Without_Adjustable_Properties_Still_Support_Starting_Fleets()
    {
        var path = Path.GetTempFileName();
        try
        {
            var catalog = JsonNode.Parse(await File.ReadAllTextAsync(StartingFleetCatalog.DefaultPath))!.AsObject();
            catalog["templates"]!["fighter"]!.AsObject().Remove("adjustable");
            await File.WriteAllTextAsync(path, catalog.ToJsonString());
            var parameter = new StartingFleetParameter(StartingFleetCatalog.Load(path, ["Ship", "Tanker"]));
            using var defaults = JsonDocument.Parse("""
                {"fleets":{"first":["fighter"],"second":["fighter"]},"initial":{"fighter":{}}}
                """);
            using var overrideAttempt = JsonDocument.Parse("""
                {"fleets":{"first":["fighter"],"second":["fighter"]},"initial":{"fighter":{"Fuel":30}}}
                """);

            parameter.Validate(defaults.RootElement);
            Assert.Throws<ArgumentException>(() => parameter.Validate(overrideAttempt.RootElement));
        }
        finally { File.Delete(path); }
    }
}
