using ICommand = Platform.Runtime.ICommand;
using App;
namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyThreadRemoval : ICommand
{
    public void Execute()
    {
        WorkerAdministration runtime;
        try { runtime = Ioc.Resolve<WorkerAdministration>("Host.Administration"); }
        catch (Exception error) { throw new InvalidOperationException("Register placement before removal.", error); }
        IoCRegistrar.Register(RuntimeDependencies.RemoveThread, args => args is [string id]
            ? runtime.RemoveThread(id) : throw new ArgumentException("Expected a thread id."));
    }
}
