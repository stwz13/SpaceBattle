using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class PluginDependencyContractTests
{
    [Fact]
    public void Missing_typed_provider_is_reported_by_key_during_planning()
    {
        const string key = "Plugins.Consumer.Missing";
        var consumer = GamePluginPackage.Prepare("consumer", [new GameMechanic(r =>
        {
            r.RequireDependency<IDisposable>(key);
            r.RegisterCommand("Plugins.Consumer.Use", (_, _) => new EmptyCommand());
        })]);
        var catalog = new Mock<IGamePluginCatalog>();
        catalog.Setup(x => x.Load(consumer.Name)).Returns(consumer);
        var library = new GameRuleLibrary(catalog.Object);
        var rules = new GameActionRules(new Dictionary<string, string[]>(), plugins: [consumer.Name]);
        Assert.Contains(key, Assert.Throws<InvalidOperationException>(() => library.Prepare(rules)).Message);
    }

    [Fact]
    public void Independent_plugins_cannot_both_own_the_game_tick()
    {
        var catalog = new Mock<IGamePluginCatalog>();
        foreach (var name in new[] { "first", "second" })
        {
            var tick = new GamePluginMacro($"Plugins.{name}.Tick");
            var package = GamePluginPackage.Prepare(name, [new GameMechanic(r =>
            {
                r.RegisterMacro(tick);
                r.RunTick(tick, _ => [], _ => true);
            })]);
            catalog.Setup(x => x.Load(name)).Returns(package);
        }
        var library = new GameRuleLibrary(catalog.Object);
        var rules = new GameActionRules(new Dictionary<string, string[]>(), plugins: ["first", "second"]);
        Assert.Contains("tick", Assert.Throws<ArgumentException>(() => library.Prepare(rules)).Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Type_Mismatch_Is_Rejected_Before_Executing_The_Consumer(bool wrong)
    {
        await using var fixture = new RuntimeFixture(1);
        using (fixture.Scope.Enter()) new RegisterIoCDependencyMacroCommand().Execute();
        var host = fixture.Runtime.Start("game");
        var expected = GamePluginService<string>.Declare("Plugins.Audit.Value");
        var package = GamePluginPackage.Prepare("audit", [new GameMechanic(r =>
        {
            if (wrong) r.RegisterService(GamePluginService<object>.Declare(expected.Key), _ => new object());
            else r.RegisterService(expected, _ => "valid");
            r.RequireDependency(expected);
            r.RegisterCommand("Plugins.Audit.Use", (services, _) => new CallbackCommand(() => Assert.Equal("valid", services.Resolve<string>(expected.Key))));
        })]);
        var catalog = new Mock<IGamePluginCatalog>();
        catalog.Setup(x => x.Load("audit")).Returns(package);
        catalog.SetupGet(x => x.Names).Returns(new[] {"audit"});
        var library = new GameRuleLibrary(catalog.Object);
        var rules = new GameActionRules(new Dictionary<string, string[]>(), plugins: ["audit"]);
        if (wrong)
        {
            Assert.Contains(expected.Key, Assert.Throws<InvalidOperationException>(() => library.Prepare(rules)).Message);
            return;
        }
        var plan = library.Prepare(rules);
        await host.Enqueue(() => RegisterIoCDependencyGamePlugins.Apply(plan, running: false)).WaitAsync(TimeSpan.FromSeconds(10));
        await host.Enqueue(() => App.Ioc.Resolve<ICommand>("Plugins.Audit.Use").Execute()).WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Typed_Requirement_Accepts_A_Subtype_Without_Calling_Its_Factory(bool compatible)
    {
        var key = GamePluginService<IDisposable>.Declare("Plugins.Test.Resource");
        var provider = GamePluginPackage.Prepare("provider", [new GameMechanic(r =>
            r.RegisterDependency<MemoryStream>(key.Key, (_, _) => throw new InvalidOperationException("factory called")))]);
        var consumer = GamePluginPackage.Prepare("consumer", [new GameMechanic(r =>
        {
            if (compatible) r.RequireDependency(key);
            else r.RequireDependency<string>(key.Key);
            r.RegisterCommand("Plugins.Test.Use", (_, _) => new CallbackCommand(() => { }));
        })]);
        var catalog = new Mock<IGamePluginCatalog>();
        catalog.Setup(x => x.Load(provider.Name)).Returns(provider);
        catalog.Setup(x => x.Load(consumer.Name)).Returns(consumer);
        var library = new GameRuleLibrary(catalog.Object);
        var rules = new GameActionRules(new Dictionary<string, string[]>(), plugins: [consumer.Name, provider.Name]);
        if (compatible) Assert.NotNull(library.Prepare(rules));
        else Assert.Contains(key.Key, Assert.Throws<InvalidOperationException>(() => library.Prepare(rules)).Message);
    }

    [Fact]
    public void Legacy_Registration_Receives_The_Service_Name()
    {
        var registration = new Mock<IGamePluginRegistration> { CallBase = true };
        registration.Object.RequireDependency<string>("Plugins.Resource");
        registration.Verify(r => r.RequireDependency("Plugins.Resource"), Times.Once);
    }
}
