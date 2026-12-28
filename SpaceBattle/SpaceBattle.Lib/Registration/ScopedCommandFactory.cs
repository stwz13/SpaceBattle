using Ioc = App.Ioc;

namespace SpaceBattle.Lib;

internal static class ScopedCommandFactory
{
    // Cache only delegates. The current game scope is selected when a command is requested.
    internal static ActionCompositionStrategy Actions { get; } = new(
        (name, arguments) => Ioc.Resolve<ICommand>(name, arguments),
        commands => Ioc.Resolve<ICommand>("Commands.Macro", commands.Cast<object>().ToArray()));

    internal static ICommand Action(string name, object context) =>
        Actions.Compose(Ioc.Resolve<string[]>(name + ".Config"), context);

    internal static ICommand Message(IMessage message) =>
        Ioc.Resolve<ICommand>(MessageDependencies.CommandKey(message.Command), message);
}
