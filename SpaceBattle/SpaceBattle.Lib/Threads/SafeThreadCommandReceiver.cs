namespace SpaceBattle.Lib;

internal sealed class SafeThreadCommandReceiver(IExceptionHandler handler) : ICommandReceiver
{
    private readonly IExceptionHandler _handler = handler ?? throw new ArgumentNullException(nameof(handler));

    public void Receive(ICommand command)
    {
        try { command.Execute(); }
        catch (Exception exception) { _handler.Handle(command, exception); }
    }
}
