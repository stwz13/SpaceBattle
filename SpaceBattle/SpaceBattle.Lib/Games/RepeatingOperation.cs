namespace SpaceBattle.Lib;

internal sealed class RepeatingOperation(ICommand step, ICommandReceiver receiver)
{
    private static readonly ICommand Inactive = new EmptyCommand();
    private CommandInjectableCommand? _active;

    public void Start()
    {
        if (_active is not null) return;
        var run = new CommandInjectableCommand();
        var send = new SendCommand(run, receiver);
        run.Inject(new MacroCommand([
            new CallbackCommand(() => Execute(run, step)),
            new CallbackCommand(() =>
            {
                if (ReferenceEquals(_active, run)) Execute(run, send);
            })
        ]));
        _active = run;
        Execute(run, send);
    }

    public void Stop()
    {
        _active?.Inject(Inactive);
        _active = null;
    }

    private void Execute(CommandInjectableCommand run, ICommand command)
    {
        try { command.Execute(); }
        catch
        {
            if (ReferenceEquals(_active, run)) Stop();
            throw;
        }
    }
}
