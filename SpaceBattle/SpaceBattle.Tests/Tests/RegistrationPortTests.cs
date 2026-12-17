using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class RegistrationPortTests
{
    [Fact]
    public void One_command_needs_only_one_registration_operation()
    {
        var port = new CommandPort();
        Add(port);
        Assert.Equal("Plugins.Probe", port.Key);
    }

    [Fact]
    public void Narrow_and_existing_paths_share_one_registry_and_validation()
    {
        var narrow = new Narrow();
        Assert.Equal("probe", GamePluginPackage.Prepare("probe", [narrow]).Name);
        Assert.Throws<InvalidOperationException>(() => GamePluginPackage.Prepare("duplicate", [narrow, new Legacy()]));
        Assert.Throws<ArgumentException>(() => GamePluginPackage.Prepare("invalid", [new Reserved()]));
    }

    [Fact]
    public void Movement_still_registers_both_toggles_through_command_and_rule_ports()
    {
        var package = GamePluginPackage.Prepare("movement", [new SpaceBattle.Plugins.MovementPlugin()]);
        Assert.Contains(package.Actions, action => action.Name == "StartMovement");
        Assert.Contains(package.Actions, action => action.Name == "StopMovement");
    }

    private static void Add(IPluginCommandRegistration commands) =>
        commands.RegisterCommand("Plugins.Probe", (_, _) => new CallbackCommand(() => { }));

    private sealed class Narrow : IGamePlugin
    {
        public void Configure(IGamePluginRegistration registration) => Add(registration);
    }

    private sealed class Legacy : IGamePlugin
    {
        public void Configure(IGamePluginRegistration registration) =>
            registration.RegisterCommand("Plugins.Probe", (_, _) => new CallbackCommand(() => { }));
    }

    private sealed class Reserved : IGamePlugin
    {
        public void Configure(IGamePluginRegistration registration) =>
            ((IPluginCommandRegistration)registration).RegisterCommand("IoC.Register", (_, _) => new CallbackCommand(() => { }));
    }

    private sealed class CommandPort : IPluginCommandRegistration
    {
        public string? Key { get; private set; }
        public void RegisterCommand(string key, Func<IGamePluginServices, object[], ICommand> create) => Key = key;
    }
}
