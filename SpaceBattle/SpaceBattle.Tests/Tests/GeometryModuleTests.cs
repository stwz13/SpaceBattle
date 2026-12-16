using App;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class GeometryModuleTests
{
    [Fact]
    public void Runtime_Has_No_Static_Link_To_Geometry_Or_Collision_Tables()
    {
        var runtime = typeof(IGamePlugin).Assembly;
        Assert.NotSame(runtime, typeof(Vector).Assembly);
        Assert.DoesNotContain(runtime.GetReferencedAssemblies(), reference =>
            reference.Name == typeof(Vector).Assembly.GetName().Name || reference.Name == "CollisionPlugin");
        IGameValueModule module = new GeometryValues();
        Assert.Throws<ArgumentNullException>(() => module.Register(null!));
        Assert.Contains(typeof(IMoving), module.Views);
        Assert.Contains(typeof(IRotating), module.Views);
    }

    [Fact]
    public void Speed_Uses_Current_Direction_And_Rounds_In_Grid_Units()
    {
        var rules = new GeometryValues().RuleValues.ToDictionary(rule => rule.Name);
        var item = new GameItem(new Dictionary<string, object>());
        var read = rules["speed"].Read(System.Text.Json.JsonSerializer.SerializeToElement(3));
        item.SetProperty("Direction", rules["angleSteps"].Read(System.Text.Json.JsonSerializer.SerializeToElement(9))(item));
        Assert.Equal(new Vector(2, 2), read(item));
        item.SetProperty("Direction", new Angle(4));
        Assert.Equal(new Vector(-3, 0), read(item));
    }

    [Theory]
    [InlineData(0, 0, 10, 0, 10, 0, 1)]
    [InlineData(-10000, 1, 10000, 1, 0, 1, 0.5)]
    [InlineData(0, 0, 10, 0, 5, 1, -1)]
    public void Point_Table_Agrees_With_Linear_Path(int x, int y, int endX, int endY, int tx, int ty, double expected)
    {
        IProjectileCollisionDetector detector = new SegmentProjectileCollisionDetector();
        var target = new GameItem(new Dictionary<string, object>());
        var contact = detector.FindContacts(new MovementSegment(new Vector(x, y), new Vector(endX, endY)),
            [(target, new MovementSegment(new Vector(tx, ty), new Vector(tx, ty)))]);
        Assert.Equal((decimal)expected, contact.Select(hit => hit.Time).DefaultIfEmpty(-1).Single());
    }

    [Fact]
    public async Task Missing_Codec_Rejects_Before_Publication_And_Retry_Restores_Twice()
    {
        const string snapshot = """
            {"gameId":"one","items":[{"id":"a","kind":"Point","properties":{"Position":{"type":"vector","value":[2,-3]}}}],"commands":[]}
            """;
        var store = new MemorySnapshotStore(new());
        store.Save("one", snapshot.Replace("vector", "missing"));
        var timeout = TimeSpan.FromSeconds(15);
        await using var first = new RuntimeFixture();
        using (first.Scope.Enter()) new RegisterIoCDependencyItemKind("Point", ["Position"]).Execute();
        var failure = await Assert.ThrowsAsync<FormatException>(() => first.Runtime.Restore(store).WaitAsync(timeout));
        Assert.Contains("missing", failure.Message);
        Assert.Empty(first.Runtime.Games);
        store.Save("one", snapshot);
        await first.Runtime.Restore(store).WaitAsync(timeout);
        await first.Runtime.SnapshotAndStop(store).WaitAsync(timeout);
        await using var second = new RuntimeFixture();
        using (second.Scope.Enter()) new RegisterIoCDependencyItemKind("Point", ["Position"]).Execute();
        await second.Runtime.Restore(store).WaitAsync(timeout);
        await Assert.Single(second.Runtime.Games).Enqueue(() => Assert.Equal(new Vector(2, -3),
            Ioc.Resolve<IBattleContext>(BattleContextDependencies.Context).Storage.Get("a").GetProperty("Position"))).WaitAsync(timeout);
    }
}
