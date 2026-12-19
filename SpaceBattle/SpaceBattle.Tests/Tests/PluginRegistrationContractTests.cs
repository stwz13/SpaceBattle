using App;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class PluginRegistrationContractTests
{
    [Fact]
    public void Generated_adapter_accepts_a_global_contract_with_an_array_property()
    {
        new App.Scopes.InitCommand().Execute();
        using var scope = new GameScope(Ioc.Resolve<object>("IoC.Scope.Create")).Enter();
        new RegisterIoCDependencyCodeGeneration().Execute();
        new RegisterIoCDependencyGeneratedAdapters([typeof(IPluginWaypoints)], []).Execute();
        var values = new[] { 1, 3, 5 };
        var item = new GameItem(new Dictionary<string, object> { ["Waypoints"] = values });
        var adapter = Ioc.Resolve<IPluginWaypoints>(GeneratedNames.AdapterDependency(typeof(IPluginWaypoints)), item);
        Assert.Equal("IPluginWaypoints", CSharpTypeName.Format(typeof(IPluginWaypoints)));
        Assert.Equal(values, adapter.Waypoints);
    }

    [Theory]
    [InlineData(FailureSite.Order)]
    [InlineData(FailureSite.Tick)]
    public void Named_actions_are_resolved_without_arguments_for_the_configured_site(FailureSite site)
    {
        var options = new NamedErrorOptions { Rules = [new NamedErrorRule(site, typeof(IOException).FullName!, "recover")] };
        var module = new NamedErrorActionModule(options, [new NamedErrorActionProbe("recover", _ => true)]);
        NamedErrorActions? actions = null;
        JwtServerComposition.Create(new ServerOptions
        {
            ModuleSettings = new JwtOptions { Secret = AuthenticationTests.Secret }.AsSettings()
        }, modules: [module], configureCommands: () =>
        {
            actions = Ioc.Resolve<NamedErrorActions>(ErrorDependencies.NamedActions);
            Assert.Throws<ArgumentException>(() => Ioc.Resolve<NamedErrorActions>(ErrorDependencies.NamedActions, "extra"));
        });
        Assert.NotNull(actions);
        Assert.True(actions.Handles(site));
        Assert.False(actions.Handles(site == FailureSite.Tick ? FailureSite.Order : FailureSite.Tick));
    }

    [Fact]
    public void Unmarked_type_cannot_be_registered_as_a_generated_command()
    {
        var error = Assert.Throws<ArgumentException>(() => GamePluginPackage.Prepare("invalid", [
            new GameMechanic(registration => registration.RegisterGeneratedCommands(typeof(PluginRegistrationContractTests)))
        ]));
        Assert.Equal("commands", error.ParamName);
    }

    [Theory]
    [InlineData("""{"plugins":[42]}""")]
    [InlineData("""{"availableActions":[false]}""")]
    public void Rule_names_cannot_be_coerced_from_other_scalars(string json)
    {
        var error = Assert.Throws<FormatException>(() => GameInputFacade.Default.ReadRules(json));
        Assert.Contains("list of names", error.Message);
    }

    [Theory]
    [InlineData("Ship")]
    [InlineData("Reserved")]
    public async Task Plugins_cannot_redefine_an_inherited_or_existing_item_kind(string kind)
    {
        await using var fixture = new RuntimeFixture();
        using (fixture.Scope.Enter()) new RegisterIoCDependencyMacroCommand().Execute();
        var host = fixture.Runtime.Start("game");
        var package = GamePluginPackage.Prepare("kinds", [new GameMechanic(registration =>
            registration.RegisterItemKind(new GamePluginItemKind(kind, ["Position"], true)))]);
        await host.Enqueue(() =>
        {
            var storage = Ioc.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage);
            var item = new GameItem(new Dictionary<string, object> { [SerializationDependencies.KindProperty] = "Reserved" });
            storage.Add("existing", item);
            var error = Assert.Throws<InvalidOperationException>(() => RegisterIoCDependencyGamePlugins.Activate(package));
            Assert.Contains(kind, error.Message);
            Assert.Same(item, storage.Get("existing"));
        }).WaitAsync(TimeSpan.FromSeconds(10));
    }
}
