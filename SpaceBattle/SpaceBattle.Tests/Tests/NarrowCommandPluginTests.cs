using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class NarrowCommandPluginTests
{
    private sealed class Commands : ICommandContribution
    {
        public void RegisterCommands(IPluginCommandRegistration commands) =>
            commands.RegisterCommand(MessageDependencies.CommandKey("Narrow"), (_, _) => new CallbackCommand(() => { }));
    }

    [Fact]
    public void Command_only_module_can_prepare_without_other_registration_methods()
    {
        Assert.NotNull(GamePluginPackage.Prepare("narrow", [new Commands()]));
    }
}
