using App;

namespace SpaceBattle.Lib;

public static class ExecutionServices
{
    public static void Bind(IExecutionLifetime server)
    {
        ArgumentNullException.ThrowIfNull(server);
        Register(ServerDependencies.Instance, args => Checked(args, server));
        Register(ServerDependencies.Start, args => Checked(args, new CallbackCommand(server.Start)));
        Register(ServerDependencies.SoftStop, args => Checked(args, new CallbackCommand(() => _ = server.SoftStop())));
        Register(ServerDependencies.HardStop, args => Checked(args, new CallbackCommand(() => _ = server.HardStop())));
    }

    private static object Checked(object[] args, object result) =>
        args.Length == 0 ? result : throw new ArgumentException("Server dependencies take no arguments.");

    private static void Register(string key, Func<object[], object> strategy) =>
        Ioc.Resolve<App.ICommand>("IoC.Register", key, strategy).Execute();
}
