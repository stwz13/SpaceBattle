using App;

namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyWorldTicks : ICommand
{
    private readonly Func<string[]> _phases;

    public RegisterIoCDependencyWorldTicks() : this(() => Ioc.Resolve<string[]>("Tick.Config")) { }

    internal RegisterIoCDependencyWorldTicks(Func<string[]> phases)
    {
        ArgumentNullException.ThrowIfNull(phases);
        _phases = phases;
    }

    public void Execute()
    {
        IoCRegistrar.Register(WorldCollisionDependencies.Before, _ => new EmptyCommand());
        IoCRegistrar.Register(MovementDependencies.Advance, _ => new EmptyCommand());
        IoCRegistrar.Register(WorldCollisionDependencies.After, _ => new EmptyCommand());
        new RegisterIoCDependencyGameTicks(_phases, GetWorldArguments).Execute();
    }

    internal static void BindInputs(Func<string[]> phases) =>
        RegisterIoCDependencyGameTicks.BindInputs(phases, GetWorldArguments);

    private static object[] GetWorldArguments() =>
        [Ioc.Resolve<IBattleContext>(BattleContextDependencies.Context).Storage.GetSnapshot()];
}
