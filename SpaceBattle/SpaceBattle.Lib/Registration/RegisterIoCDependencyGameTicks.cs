using ICommand = Platform.Runtime.ICommand;
using App;

namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyGameTicks(Func<string[]> phases, Func<object[]> arguments) : ICommand
{
    private const string Arguments = "GameTicks.Arguments";

    public RegisterIoCDependencyGameTicks() : this(() => [], () => []) { }

    public void Execute()
    {
        var repeat = new LongOperationFactory();
        BindInputs(phases, arguments);
        IoCRegistrar.Register(RegisterIoCDependencyGamePlugins.TickCompleted, _ => (Action)(() => { }));
        IoCRegistrar.Register(GameTickDependencies.Step, args => args.Length == 0
            ? new GameTickCommand(
                () => ScopedCommandFactory.Actions.Compose(
                    Ioc.Resolve<IEnumerable<string>>(RegisterIoCDependencyGamePlugins.TickPhases),
                    Ioc.Resolve<object[]>(Arguments)),
                Ioc.Resolve<Action>(RegisterIoCDependencyGamePlugins.TickCompleted))
            : throw new ArgumentException("A game tick step takes no arguments."));
        IoCRegistrar.Register(GameTickDependencies.Create, args => args is [ICommandReceiver receiver]
            ? repeat.Create(Ioc.Resolve<ICommand>(GameTickDependencies.Step), receiver)
            : throw new ArgumentException("A game tick operation requires a command receiver."));
    }

    public static void BindInputs(Func<string[]> phases, Func<object[]> arguments)
    {
        ArgumentNullException.ThrowIfNull(phases);
        ArgumentNullException.ThrowIfNull(arguments);
        IoCRegistrar.Register(RegisterIoCDependencyGamePlugins.TickPhases, _ => phases());
        IoCRegistrar.Register(Arguments, _ => arguments());
    }
}
