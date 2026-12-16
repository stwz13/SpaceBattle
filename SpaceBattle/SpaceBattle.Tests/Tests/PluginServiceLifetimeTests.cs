using System.Text.Json;
using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class PluginServiceLifetimeTests
{
    [Fact]
    public async Task Resolutions_Respect_The_Lifetime_In_Each_Game()
    {
        await using var fixture = new RuntimeFixture(1);
        using (fixture.Scope.Enter()) new RegisterIoCDependencyMacroCommand().Execute();
        var shared = GamePluginService<object>.Declare("Plugins.Probe.Shared");
        var transient = GamePluginService<object>.DeclareTransient("Plugins.Probe.Transient");
        var package = GamePluginPackage.Prepare("probe", [new GameMechanic(r =>
        {
            r.RegisterService(shared, _ => new object());
            r.RegisterService(transient, _ => new object());
        })]);
        var instances = new List<object>();
        foreach (var id in new[] { "one", "two" })
        {
            var game = fixture.Runtime.Start(id);
            await game.Enqueue(() =>
            {
                RegisterIoCDependencyGamePlugins.Activate(package);
                var value = App.Ioc.Resolve<object>(shared.Key);
                Assert.Same(value, App.Ioc.Resolve<object>(shared.Key));
                Assert.NotSame(App.Ioc.Resolve<object>(transient.Key), App.Ioc.Resolve<object>(transient.Key));
                instances.Add(value);
            }).WaitAsync(TimeSpan.FromSeconds(10));
        }
        Assert.NotSame(instances[0], instances[1]);
    }

    [Theory]
    [InlineData("IoC.Register")]
    [InlineData("World.State.MovementSegments")]
    [InlineData("Plugins.")]
    [InlineData("Plugins.Key ")]
    public void Reserved_And_Invalid_Names_Are_Rejected(string key) =>
        Assert.Throws<ArgumentException>(() => GamePluginService<object>.DeclareTransient(key));

    [Fact]
    public void Changing_Lifetime_Does_Not_Bypass_Duplicate_Validation()
    {
        const string key = "Plugins.Probe.Service";
        var plugin = new GameMechanic(r =>
        {
            r.RegisterService(GamePluginService<object>.Declare(key), _ => new object());
            r.RegisterService(GamePluginService<object>.DeclareTransient(key), _ => new object());
        });
        Assert.Contains(key, Assert.Throws<InvalidOperationException>(() =>
            GamePluginPackage.Prepare("duplicate", [plugin])).Message);
    }

    [Fact]
    public void Parameter_Fallback_Is_Lazy_And_Invalid_Values_Are_Not_Silently_Replaced()
    {
        var values = new Dictionary<string, JsonElement>();
        var services = new Mock<IGamePluginServices>();
        services.Setup(s => s.Resolve<IReadOnlyDictionary<string, JsonElement>>("GameRules.ParameterValues",
            It.IsAny<object[]>())).Returns(values);
        var parameter = new GameClassParameter<string>("Probe", v => v.GetString()!, _ => throw new Exception());
        Assert.Equal("default", services.Object.ReadParameter(parameter, () => "default"));
        values[parameter.Name] = JsonSerializer.SerializeToElement("custom");
        Assert.Equal("custom", services.Object.ReadParameter(parameter, () => throw new Exception()));
        values[parameter.Name] = JsonSerializer.SerializeToElement(1);
        Assert.Throws<ArgumentException>(() => services.Object.ReadParameter(parameter, () => "default"));
    }
}
