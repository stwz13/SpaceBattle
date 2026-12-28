using Platform.Contracts;

namespace Adapters.Execution;

public sealed class SharedExecutionModule(IWorkPool workers, string key) : IApplicationModule
{
    public string Id => "execution";
    public int SdkVersion => 1;

    public void Configure(IModuleRegistration registration)
    {
        registration.ProvideFactory<IHandler<Func<Reply>, Reply>, SharedDispatch>(
            () => new SharedDispatch(workers, key), Lifetime.Call);
        registration.Provide<IOperationDeadline, WorkerDeadline>(Lifetime.Process);
        ExecutionModule.RegisterQueries(registration);
    }
}
