using App;

namespace SpaceBattle.Lib;

public sealed class SharedWorkerExtension(IWorkerHost host) : IBattleBinding
{
    private readonly IWorkerHost _host = host ?? throw new ArgumentNullException(nameof(host));
    public WorkerSettings Settings => _host.Settings;
    public IManagedGameRegistry Registry { get; private set; } = null!;
    public IGameInputFacade Input { get; private set; } = null!;
    public SemaphoreSlim Lifecycle { get; private set; } = null!;

    public void Bind(IExceptionHandler errors)
    {
        var execution = _host.Attach(errors);
        ExecutionServices.Bind(execution);
        IoCRegistrar.Register(RoutingDependencies.Ring, _ => execution);
        IoCRegistrar.Register(RoutingDependencies.Thread, args => execution.Find((string)args[0]));
    }

    public void Configure(BattleExtensionRegistration registration)
    {
        registration.AfterCommands(_ =>
        {
            Input = Ioc.Resolve<IGameInputFacade>(GameInputDependencies.Facade);
            Registry = Ioc.Resolve<IManagedGameRegistry>(RuntimeServiceDependencies.Registry);
            Lifecycle = Ioc.Resolve<SemaphoreSlim>(RuntimeServiceDependencies.Lifecycle);
            var execution = Ioc.Resolve<IApplicationBinding>(ServerDependencies.Instance);
            execution.RegisterPlacement(GamePlacement.Create(execution.Find));
        });
    }
}
