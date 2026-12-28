namespace Platform.Runtime;

internal sealed class ApplicationCommand(IWorkAdmission lifetime, ICommandReceiver receiver,
    ICommand command, Func<bool> disabled) : IApplicationWork
{
    public object Owner => lifetime;
    public void Execute()
    {
        try
        {
            if (!lifetime.Canceled && !disabled()) receiver.Receive(command);
        }
        catch (Exception error) { lifetime.Fail(error); }
        finally { lifetime.Leave(); }
    }
}
