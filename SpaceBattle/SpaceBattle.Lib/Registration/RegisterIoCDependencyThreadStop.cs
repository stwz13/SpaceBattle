namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyThreadStop : ICommand
{
    private readonly string _key;
    private readonly Func<IServerThread, IExceptionFactory, ICommand> _command;

    public RegisterIoCDependencyThreadStop(string key, Func<IThreadStopStrategy> create)
        : this(key, (thread, errors) => new StopThreadCommand(thread, errors, create()))
    {
        ArgumentNullException.ThrowIfNull(create);
    }

    internal RegisterIoCDependencyThreadStop(string key, Func<IServerThread, IExceptionFactory, ICommand> command)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        _key = key;
        ArgumentNullException.ThrowIfNull(command);
        _command = command;
    }

    public void Execute() => App.Ioc.Resolve<App.ICommand>("IoC.Register", _key,
        (object[] args) =>
        {
            if (args.Length != 1 || args[0] is not IServerThread thread)
                throw new ArgumentException("A stop command requires the server thread it stops.");

            return _command(thread, App.Ioc.Resolve<IExceptionFactory>(ExceptionDependencies.Factory));
        }).Execute();
}
