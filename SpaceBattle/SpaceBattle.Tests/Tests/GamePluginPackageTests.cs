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

    private static ICommand Empty(IGamePluginServices services, object[] arguments) => new EmptyCommand();

    private sealed class Plugin(Action<IGamePluginRegistration> configure) : IGamePlugin
    {
        public void Configure(IGamePluginRegistration registration) => configure(registration);
    }
}
