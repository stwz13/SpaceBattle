namespace SpaceBattle.Lib;

public sealed class CommandInjectableCommand : ICommand, ICommandInjectable
{
    private ICommand? _command;

    public void Inject(ICommand command) =>
        _command = command ?? throw new ArgumentNullException(nameof(command));

    public void Execute() =>
        (_command ?? throw new InvalidOperationException("No command has been injected.")).Execute();
}
