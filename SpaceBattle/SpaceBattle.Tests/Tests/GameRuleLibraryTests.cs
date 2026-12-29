using System.Text.Json;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class GameRuleLibraryTests
{
    private static readonly GamePluginAction Movement = new("Movement", ["CheckedMove"], ["CheckedMove"], fixedSequence: true);
    private static readonly GamePluginAction Rotation = new("Rotation", ["Rotate"], ["Rotate"]);

    [Fact]
    public void Only_Declared_Actions_And_Their_Approved_Compositions_Can_Be_Selected()
    {
        var standard = GamePluginPackage.Prepare("standard", [new Package(registration =>
        {
            registration.RegisterCommand("GameRules.Steps.CheckedMove.Create", (_, _) => new EmptyCommand());
            registration.RegisterCommand("GameRules.Steps.Rotate.Create", (_, _) => new EmptyCommand());
            registration.RegisterAction(Movement);
            registration.RegisterAction(Rotation);
        })]);
        var library = new GameRuleLibrary(new Packages(standard));
        library.Prepare(Rules("Rotation", ["Rotate", "Rotate"], ["Rotation"]));
        Assert.Throws<ArgumentException>(() => library.Prepare(Rules("Movement", ["CheckedMove", "CheckedMove"], ["Movement"])));
        Assert.Throws<ArgumentException>(() => library.Prepare(Rules("Rotation", ["Rotate"], ["Shoot"])));
        Assert.Throws<ArgumentException>(() => library.Prepare(Rules("Unknown", ["Rotate"], [])));
        Assert.Throws<ArgumentException>(() => library.Prepare(Rules("Rotation", Enumerable.Repeat("Rotate", 17).ToArray(), [])));
        Assert.Throws<ArgumentException>(() => Rules("Rotation", ["Rotate"], ["Rotation", "Rotation"]));
    }

    [Fact]
    public void Plugin_Action_Requires_Registered_Steps_And_Conflicts_Are_Rejected()
    {
        var engine = new Package(registration =>
        {
            registration.RequireGameStart();
            registration.RegisterCommand("GameRules.Steps.BrakeStep.Create", (_, _) => new EmptyCommand());
            registration.RegisterAction(new GamePluginAction("Brake", ["BrakeStep"], ["BrakeStep"]));
        });
        var a = GamePluginPackage.Prepare("a@1", [engine]);
        var b = GamePluginPackage.Prepare("b@1", [engine]);
        Assert.True(a.RequiresGameStart);
        var library = new GameRuleLibrary(new Packages(a, b));
        library.Prepare(Rules("Brake", ["BrakeStep"], ["Brake"], ["a@1"]));
        Assert.Throws<InvalidOperationException>(() => library.Prepare(Rules("Brake", ["BrakeStep"], ["Brake"], ["a@1", "b@1"])));
        var incomplete = GamePluginPackage.Prepare("incomplete", [new Package(registration =>
            registration.RegisterAction(new GamePluginAction("Brake", ["BrakeStep"], ["BrakeStep"])))]);
        var withoutStep = new GameRuleLibrary(new Packages(incomplete));
        Assert.Throws<ArgumentException>(() => withoutStep.Prepare(Rules("Brake", ["BrakeStep"], ["Brake"], ["incomplete"])));
        var step = GamePluginPackage.Prepare("step", [new Package(registration =>
            registration.RegisterCommand("GameRules.Steps.BrakeStep.Create", (_, _) => new EmptyCommand()))]);
        new GameRuleLibrary(new Packages(incomplete, step))
            .Prepare(Rules("Brake", ["BrakeStep"], ["Brake"], ["incomplete", "step"]));
        Assert.Throws<InvalidOperationException>(() => GamePluginPackage.Prepare("duplicate", [new Package(registration =>
        {
            var kind = new GamePluginItemKind("Hazard", ["Position"], true);
            registration.RegisterItemKind(kind);
            registration.RegisterItemKind(kind);
        })]));
    }

    [Fact]
    public void Json_Parsers_Preserve_An_Explicitly_Empty_Availability_List()
    {
        var document = JsonSerializer.SerializeToElement(new { plugins = new[] { "sample@1" },
            availableActions = Array.Empty<string>(), actions = new Dictionary<string, string[]>() });
        var rules = GameInputCompatibility.ToRules(GameInputFacade.Default.ReadRules(document.GetRawText()));
        Assert.Equal("sample@1", Assert.Single(rules.Plugins));
        Assert.Empty(rules.AvailableActions!);
    }

    [Fact]
    public void Dependencies_Use_Exact_Package_Ids_And_Reject_Cycles()
    {
        var consumer = GamePluginPackage.Prepare("consumer@1", [new Consumer()]);
        var provider = GamePluginPackage.Prepare("provider@1", [new Provider()]);
        var cycle = GamePluginPackage.Prepare("provider@1", [new CyclicProvider()]);
        GameRulePlan Prepare(GamePluginPackage[] packages, params string[] selection) =>
            new GameRuleLibrary(new Packages(packages)).Prepare(
                new GameActionRules(new Dictionary<string, string[]>(), plugins: selection));
        Prepare([consumer, provider], "consumer@1", "provider@1");
        Assert.Contains("requires package 'provider@1'",
            Assert.Throws<InvalidOperationException>(() => Prepare([consumer], "consumer@1")).Message);
        Assert.Contains("Cyclic",
            Assert.Throws<InvalidOperationException>(() => Prepare([consumer, cycle], "consumer@1", "provider@1")).Message);
    }

    [DependsOn("provider@1")]
    private sealed class Consumer : IGamePlugin
    {
        public void Configure(IGamePluginRegistration registration) =>
            registration.RegisterCommand("Plugins.Consumer.Step", (_, _) => new EmptyCommand());
    }

    private sealed class Provider : IGamePlugin
    {
        public void Configure(IGamePluginRegistration registration) =>
            registration.RegisterCommand("Plugins.Provider.Step", (_, _) => new EmptyCommand());
    }

    [DependsOn("consumer@1")]
    private sealed class CyclicProvider : IGamePlugin
    {
        public void Configure(IGamePluginRegistration registration) => new Provider().Configure(registration);
    }

    private static GameActionRules Rules(string name, string[] steps, string[] available, string[]? plugins = null) =>
        new(new Dictionary<string, string[]> { [name] = steps }, plugins: plugins ?? ["standard"], availableActions: available);

    private sealed class Packages(params GamePluginPackage[] packages) : IGamePluginCatalog
    {
        public IReadOnlyList<string> Names => packages.Select(package => package.Name).ToArray();
        public GamePluginPackage Load(string name) => packages.Single(package => package.Name == name);
    }

    private sealed class Package(Action<IGamePluginRegistration> configure) : IGamePlugin
    {
        public void Configure(IGamePluginRegistration registration) => configure(registration);
    }
}
