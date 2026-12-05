namespace SpaceBattle.Lib;

public sealed class LongOperationFactory
{
    public LongOperationCommands Create(ICommand step, ICommandReceiver receiver)
    {
        ArgumentNullException.ThrowIfNull(step);
        ArgumentNullException.ThrowIfNull(receiver);
        var operation = new RepeatingOperation(step, receiver);
        return new LongOperationCommands(new StartCommand(operation.Start), new StopCommand(operation.Stop));
    }
}
