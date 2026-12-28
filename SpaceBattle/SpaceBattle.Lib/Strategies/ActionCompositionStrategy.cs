namespace SpaceBattle.Lib;

public sealed class ActionCompositionStrategy
{
    private readonly Func<string, object[], ICommand> _command;
    private readonly Func<ICommand[], ICommand> _macro;

    public ActionCompositionStrategy(Func<string, object[], ICommand> command, Func<ICommand[], ICommand> macro)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(macro);
        _command = command;
        _macro = macro;
    }

    public ICommand Compose(IEnumerable<string> names, params object[] arguments) =>
        _macro(names.Select(name => _command(name, arguments)).ToArray());
}
