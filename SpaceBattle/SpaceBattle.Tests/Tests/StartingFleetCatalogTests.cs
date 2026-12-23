using System.Text.Json;
using System.Text.Json.Nodes;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class StartingFleetCatalogTests
{
    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"fleets":{}}""")]
    [InlineData("""{"fleets":{" ":["fighter"],"second":["fighter"]}}""")]
    [InlineData("""{"fleets":{"first":null,"second":["fighter"]}}""")]
    [InlineData("""{"fleets":{"first":["fighter"],"second":["fighter"]},"overrides":[{"player":"first","slot":1,"properties":{}}]}""")]
    public void Invalid_Fleet_Selection_Is_Rejected(string json)
    {
        var catalog = StartingFleetCatalog.Load(StartingFleetCatalog.DefaultPath, ["Ship", "Tanker"]);
        using var selection = JsonDocument.Parse(json);

        Assert.Throws<ArgumentException>(() => new StartingFleetPlanner(catalog).Validate(selection.RootElement));
    }

    [Fact]
    public void Fleet_Composition_Requires_A_Catalog_And_A_Prototype_Factory()
    {
        var catalog = StartingFleetCatalog.Load(StartingFleetCatalog.DefaultPath, ["Ship", "Tanker"]);
        Assert.Throws<ArgumentNullException>("catalog", () => new StartingFleetPlanner(null!));
        Assert.Throws<ArgumentNullException>("prototypes", () => new StartingFleetPlanner(catalog, null!));
        Assert.Throws<ArgumentNullException>("planner", () => new SpaceBattle.Plugins.StartingFleetPlugin(null!));
    }

    [Fact]
    public void Fleet_Selection_Must_Match_The_Lobby_Roster()
    {
        var catalog = StartingFleetCatalog.Load(StartingFleetCatalog.DefaultPath, ["Ship", "Tanker"]);
        using var selection = JsonDocument.Parse("""{"fleets":{"first":["fighter"],"second":["fighter"]}}""");
        var planner = new StartingFleetPlanner(catalog);

        Assert.Throws<ArgumentException>(() => planner.ValidateRoster(selection.RootElement, ["first", "third"]));
        planner.ValidateRoster(selection.RootElement, ["second", "first"]);
    }

    [Theory]
    [InlineData("underflow")]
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
            var changes = new Dictionary<string, Action>
            {
                ["underflow"] = () =>
                {
                    catalog["maxSize"] = 2;
                    catalog["spawns"]![0]!["y"] = int.MinValue;
                    catalog["spawns"]![0]!["step"] = -1;
                },
                ["overlap"] = () => catalog["spawns"]![1]!["x"] = catalog["spawns"]![0]!["x"]!.DeepClone(),
                ["empty-size"] = () => catalog["maxSize"] = 0,
                ["missing-spawn"] = () => catalog["spawns"]![1] = null,
                ["zero-step"] = () => catalog["spawns"]![0]!["step"] = 0,
                ["out-of-bounds-spawn"] = () =>
                {
                    catalog["spawns"]![0]!["y"] = int.MaxValue;
                    catalog["spawns"]![0]!["step"] = 1;
                },
                ["no-templates"] = () => templates.Clear(),
                ["unnamed-template"] = () => templates[" "] = fighter.DeepClone(),
                ["blank-kind"] = () => fighter["kind"] = " ",
                ["empty-properties"] = () => fighter["properties"] = null,
                ["reserved"] = () => fighter["properties"]!["Owner"] = "p1",
                ["range"] = () => fighter["adjustable"]!["Ammo"]!["max"] = 1,
                ["unregistered-type"] = () => fighter["properties"]!["Ammo"]!["type"] = "unsupported",
                ["missing-value"] = () => fighter["properties"]!["Ammo"]!.AsObject().Remove("value"),
                ["incompatible"] = () =>
                {
                    var copy = fighter.DeepClone();
                    copy["properties"]!.AsObject().Remove("Health");
                    templates["another-fighter"] = copy;
                },
            };
            changes[problem]();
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

        Assert.Throws<ArgumentException>(() => new StartingFleetPlanner(catalog).Validate(proposal.RootElement));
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
            var parameter = new StartingFleetPlanner(StartingFleetCatalog.Load(path, ["Ship", "Tanker"]));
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
