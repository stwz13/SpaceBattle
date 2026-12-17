using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class PluginGraphTests
{
    private static readonly GamePluginService<object> A = GamePluginService<object>.Declare("Plugins.Graph.A");
    private static readonly GamePluginService<object> B = GamePluginService<object>.Declare("Plugins.Graph.B");

    [Theory]
    [InlineData("Cycle")]
    [InlineData("Missing service")]
    [InlineData("Expected")]
    [InlineData("Shared service captures")]
    public async Task Declared_bad_edges_reject_before_activation(string failure)
    {
        var package = GamePluginPackage.Prepare("graph", [new GameMechanic(r =>
        {
            r.RegisterFrom(A, B, _ => new object());
            if (failure == "Cycle") r.RegisterFrom(B, A, _ => new object());
            if (failure == "Shared service captures")
                r.RegisterService(GamePluginService<object>.DeclareTransient(B.Key), _ => new object());
            if (failure == "Expected")
            {
                r.RegisterService(B, _ => new object());
                r.RegisterFrom(GamePluginService<string>.Declare("Plugins.Graph.C"),
                    GamePluginService<string>.Declare(B.Key), s => s);
            }
        })]);
        await using var fixture = new RuntimeFixture(1);
        var game = fixture.Runtime.Start("game");
        await game.Enqueue(() =>
        {
            var error = Assert.Throws<InvalidOperationException>(() => RegisterIoCDependencyGamePlugins.Activate(package));
            Assert.Contains(failure, error.Message);
            Assert.Contains(B.Key, error.Message);
        }).WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task Late_recursion_is_bounded_and_the_next_resolution_succeeds()
    {
        var recursive = GamePluginService<object>.DeclareTransient("Plugins.Graph.Late");
        var package = GamePluginPackage.Prepare("graph", [new GameMechanic(r =>
        {
            r.RegisterService(GamePluginService<string>.Declare(B.Key), _ => "valid");
            r.RegisterFrom(A, B, value => value);
            r.RegisterService(recursive, scope => scope.Resolve<object>(recursive.Key));
        })]);
        await using var fixture = new RuntimeFixture(1);
        await fixture.Runtime.Start("game").Enqueue(() =>
        {
            RegisterIoCDependencyGamePlugins.Activate(package);
            var error = Assert.Throws<InvalidOperationException>(() => App.Ioc.Resolve<object>(recursive.Key));
            Assert.Contains(recursive.Key, error.Message);
            Assert.Equal("valid", App.Ioc.Resolve<object>(A.Key));
        }).WaitAsync(TimeSpan.FromSeconds(10));
    }
}
