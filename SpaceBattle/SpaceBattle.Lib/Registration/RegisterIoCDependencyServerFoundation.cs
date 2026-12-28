namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyServerFoundation(SchedulerOptions scheduling, IExecutionRegistration execution) : ICommand
{
    internal BattleExtensionRegistration? Extensions { get; init; }

    public void Execute()
    {
        new RegisterIoCDependencyExceptionFactory().Execute();
        new RegisterIoCDependencyGameWorldFactory(Extensions?.Worlds ?? new GameWorldFactory()).Execute();
        new RegisterIoCDependencyGameItemFactory { Factory = Extensions?.GameItems }.Execute();
        new RegisterIoCDependencyGameQuantum(TimeSpan.FromMilliseconds(scheduling.QuantumMilliseconds)).Execute();
        new RegisterIoCDependencyGame { CreateQueue = Extensions?.GameQueues ?? (() => new GameQueue()) }.Execute();
        var handler = new DeferredExceptionHandler();
        IoCRegistrar.Register(ServerThreadDependencies.ExceptionHandler, _ => handler);
        new RegisterIoCDependencyGameRunner { Factory = Extensions?.GameRunners ?? new GameRunnerFactory() }.Execute();
        new RegisterIoCDependencyMessages().Execute();
        execution.Bind(handler);
    }
}
