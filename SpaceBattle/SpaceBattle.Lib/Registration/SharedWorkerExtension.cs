using App;

namespace SpaceBattle.Lib;

public sealed class SharedWorkerExtension(IWorkerHost host) : IServerExtension
{
    private readonly IWorkerHost _host = host ?? throw new ArgumentNullException(nameof(host));
    public IManagedGameRegistry Registry { get; private set; } = null!;
    public SemaphoreSlim Lifecycle { get; private set; } = null!;

    public void Configure(ServerExtensionRegistration registration)
    {
        registration.Workers = _host;
        registration.AfterCommands(_ =>
        {
            Registry = Ioc.Resolve<IManagedGameRegistry>(RuntimeServiceDependencies.Registry);
            Lifecycle = Ioc.Resolve<SemaphoreSlim>(RuntimeServiceDependencies.Lifecycle);
        });
    }
}
