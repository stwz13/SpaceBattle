using System.Text.Json;
using System.Text.Json.Nodes;
using Moq;
using SpaceBattle.Lib;
using SpaceBattle.Plugins;

namespace SpaceBattle.Tests;

public sealed class CollisionCatalogContractTests
{
    private const string Leaf = "[0,0,0,0]";

    [Theory]
    [InlineData(2, "[[[0,0,0,0]]]", "[0]", "version")]
    [InlineData(1, "[]", "[0]", "every shape pair")]
    [InlineData(1, "[[]]", "[0]", "every shape pair")]
    [InlineData(1, "[[[0,0,0,0]]]", "[]", "orientation mapping")]
    [InlineData(1, "[[[0,0,0,0]]]", "[0,0]", "orientation mapping")]
    [InlineData(1, "[[[0,0,0,0]]]", "[-1]", "orientation mapping")]
    [InlineData(1, "[[[0,0,0,0]]]", "[0,0,0,1]", "orientation mapping")]
    public void Invalid_Catalogs_Are_Rejected_At_Package_Preparation(int version, string trees, string mapping, string reason)
    {
        var catalog = new { version, trees = JsonNode.Parse(trees), kinds = new { Hull = JsonNode.Parse(mapping) } };
        var error = Assert.Throws<FormatException>(() => WithCatalog(catalog, settings =>
            GamePluginPackage.Prepare("collision-test", [new CollisionPlugin()], settings)));
        Assert.Contains(reason, error.Message);
    }

    [Theory]
    [InlineData("null", "tree node")]
    [InlineData("[0,0,0]", "tree node")]
    [InlineData("[1,0,0,0]", "tree bounds")]
    [InlineData("[0,1,0,0]", "tree bounds")]
    public void Invalid_Subtrees_Are_Rejected_Before_Any_Game_Starts(string node, string reason)
    {
        var error = Assert.Throws<FormatException>(() => PrepareTree(node));
        Assert.Contains(reason, error.Message);
    }

    [Fact]
    public void A_Tree_At_The_Maximum_Depth_Loads_But_A_Deeper_Tree_Is_Rejected()
    {
        static string Branch(string child) => $"[0,0,0,0,{child},{Leaf}]";
        var tree = Enumerable.Range(0, 10).Aggregate(Leaf, (child, _) => Branch(child));
        Assert.Equal("collision-test", PrepareTree(tree).Name);
        Assert.Throws<FormatException>(() => PrepareTree(Branch(tree)));
    }

    [Fact]
    public void Configured_Shapes_Return_The_First_Contact_In_Either_Direction()
    {
        var catalog = new
        {
            version = 1, kinds = new { Hull = new[] { 0, 0, 0, 0 }, Dot = new[] { 0 } },
            trees = JsonNode.Parse("[[[0,0,4,0,[0,0,0,0],[4,0,4,0]]]]")
        };
        var pairs = WithCatalog(catalog, settings =>
        {
            var registration = new Mock<IGamePluginRegistration>();
            registration.SetupGet(value => value.ServerSettings).Returns(settings);
            ICollisionPairDetector? detector = null;
            registration.Setup(value => value.RegisterService(CollisionDependencies.PairDetector,
                    It.IsAny<Func<IGamePluginServices, ICollisionPairDetector>>()))
                .Callback<GamePluginService<ICollisionPairDetector>, Func<IGamePluginServices, ICollisionPairDetector>>(
                    (_, create) => detector = create(Mock.Of<IGamePluginServices>()));
            new CollisionPlugin().Configure(registration.Object);
            return Assert.IsAssignableFrom<ICollisionPairDetector>(detector);
        });
        var hull = new GameItem(new Dictionary<string, object> { ["Kind"] = "Hull", ["Direction"] = new Angle(7) });
        var dot = new GameItem(new Dictionary<string, object> { ["Kind"] = "Dot" });
        var unknown = new GameItem(new Dictionary<string, object> { ["Kind"] = "Unmapped" });
        var still = PathAlongX(0, 0);
        Assert.Equal(.25m, pairs.FirstContact(hull, still, dot, PathAlongX(-1, 3)));
        Assert.Equal(.25m, pairs.FirstContact(hull, still, unknown, PathAlongX(3, -1)));
        Assert.Equal(.5m, pairs.FirstContact(hull, still, dot, PathAlongX(1, 3)));
        Assert.Null(pairs.FirstContact(hull, still, dot, PathAlongX(1, 3, 1)));
        var noHeading = new GameItem(new Dictionary<string, object> { ["Kind"] = "Hull" });
        Assert.Throws<InvalidOperationException>(() => pairs.FirstContact(noHeading, still, dot, still));
    }

    private static MovementSegment PathAlongX(int from, int to, int y = 0) =>
        new(new Vector(from, y), new Vector(to, y));

    private static GamePluginPackage PrepareTree(string node) =>
        WithCatalog(new { version = 1, trees = JsonNode.Parse("[[" + node + "]]"), kinds = new { Dot = new[] { 0 } } },
            settings => GamePluginPackage.Prepare("collision-test", [new CollisionPlugin()], settings));

    private static T WithCatalog<T>(object catalog, Func<JsonElement, T> read)
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, JsonSerializer.Serialize(catalog));
            return read(JsonSerializer.SerializeToElement(new { catalogPath = path }));
        }
        finally { File.Delete(path); }
    }
}
