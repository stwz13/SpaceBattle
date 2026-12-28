namespace SpaceBattle.Lib;

public class IoCMessageInterpreter : IMessageInterpreter
{
    private readonly Func<IMessage, ICommand> _command;

    public IoCMessageInterpreter() : this(ScopedCommandFactory.Message) { }

    public IoCMessageInterpreter(Func<IMessage, ICommand> command)
    {
        ArgumentNullException.ThrowIfNull(command);
        _command = command;
    }

    public ICommand Interpret(IMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return _command(message);
    }
}
