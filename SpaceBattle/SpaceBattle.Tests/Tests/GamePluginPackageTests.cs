using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class GamePluginPackageTests
{
    [Theory]
    [InlineData(GameTickDependencies.Step)]
    [InlineData(GameTickDependencies.Create)]
    [InlineData(WorldCollisionDependencies.MovementSegments)]
    [InlineData("IoC.Register")]
    public void Runtime_Infrastructure_Cannot_Be_Replaced_As_A_Game_Command(string key)
    {
        var command = new Plugin(registration => registration.RegisterCommand(key, Empty));
        Assert.Throws<ArgumentException>(() => GamePluginPackage.Prepare("reserved", [command]));

        var phase = new Plugin(registration => registration.SetTickPhases(key));
        Assert.Throws<ArgumentException>(() => GamePluginPackage.Prepare("reserved", [phase]));
    }

    [Fact]
    public void Conflicting_Or_Empty_Declarations_Are_Rejected_Before_Activation()
    {
        Assert.Throws<InvalidOperationException>(() => GamePluginPackage.Prepare("empty", []));

        var command = new Plugin(registration => registration.RegisterCommand("Plugins.Probe", Empty));
        Assert.Throws<InvalidOperationException>(() => GamePluginPackage.Prepare("commands", [command, command]));

        var phases = new Plugin(registration => registration.SetTickPhases(WorldCollisionDependencies.Check));
        Assert.Throws<InvalidOperationException>(() => GamePluginPackage.Prepare("phases", [phases, phases]));
    }

    [Fact]
    public void A_Service_Declaration_Can_Stand_Alone_And_Rejects_Duplicate_Or_Null_Inputs()
    {
        var key = GamePluginService<object>.Declare("Plugins.Probe.State");
        var service = new Plugin(registration => registration.RegisterService(key, _ => new object()));
        Assert.Equal("probe", GamePluginPackage.Prepare("probe", [service]).Name);
        Assert.Throws<InvalidOperationException>(() => GamePluginPackage.Prepare("duplicate", [service, service]));
        Assert.Throws<ArgumentNullException>(() => GamePluginPackage.Prepare("no-contract",
            [new Plugin(registration => registration.RegisterService<object>(null!, _ => new object()))]));
        Assert.Throws<ArgumentNullException>(() => GamePluginPackage.Prepare("no-factory",
            [new Plugin(registration => registration.RegisterService(key, null!))]));
        Assert.Throws<ArgumentException>(() => GamePluginService<object>.Declare("GameTicks.Step"));
    }

    [Fact]
    public void A_Snapshot_Section_Can_Stand_Alone_And_Rejects_Duplicate_Or_Null_Handlers()
    {
        var snapshot = new Plugin(registration => registration.RegisterSnapshotSection("probe", _ => null, (_, _) => { }));
        Assert.Equal("snapshot", GamePluginPackage.Prepare("snapshot", [snapshot]).Name);
        Assert.Throws<InvalidOperationException>(() => GamePluginPackage.Prepare("duplicate", [snapshot, snapshot]));
        Assert.Throws<ArgumentException>(() => GamePluginPackage.Prepare("unnamed",
            [new Plugin(registration => registration.RegisterSnapshotSection("", _ => null, (_, _) => { }))]));
        Assert.Throws<ArgumentNullException>(() => GamePluginPackage.Prepare("no-writer",
            [new Plugin(registration => registration.RegisterSnapshotSection("probe", null!, (_, _) => { }))]));
        Assert.Throws<ArgumentNullException>(() => GamePluginPackage.Prepare("no-reader",
            [new Plugin(registration => registration.RegisterSnapshotSection("probe", _ => null, null!))]));
    }

    [Fact]
    public void Generated_Commands_Must_Use_An_Adaptable_Constructor_And_A_Unique_Game_Key()
    {
        const string key = "Plugins.Probe";
        var unsupported = new Plugin(registration => registration.RegisterGeneratedCommand<EmptyCommand>(key));
        Assert.Throws<ArgumentException>(() => GamePluginPackage.Prepare("unsupported", [unsupported]));

        var generated = new Plugin(registration => registration.RegisterGeneratedCommand<MoveCommand>(key));
        var manual = new Plugin(registration => registration.RegisterCommand(key, Empty));
        Assert.Throws<InvalidOperationException>(() => GamePluginPackage.Prepare("duplicate", [generated, manual]));
        Assert.Throws<InvalidOperationException>(() => GamePluginPackage.Prepare("duplicate", [manual, generated]));
    }

    private static ICommand Empty(IGamePluginServices services, object[] arguments) => new EmptyCommand();

    private sealed class Plugin(Action<IGamePluginRegistration> configure) : IGamePlugin
    {
        public void Configure(IGamePluginRegistration registration) => configure(registration);
    }
}
