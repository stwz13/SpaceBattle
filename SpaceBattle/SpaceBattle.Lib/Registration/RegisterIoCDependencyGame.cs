using ICommand = Platform.Runtime.ICommand;
using App;

namespace SpaceBattle.Lib;

public class RegisterIoCDependencyGame : ICommand
{
    internal Func<IGameQueue> CreateQueue { get; init; } = () => new GameQueue();

    public void Execute()
    {
        IoCRegistrar.Register(GameDependencies.Queue, args => args.Length == 0 ? CreateQueue()
            : throw new ArgumentException("A game queue takes no arguments."));
        IoCRegistrar.Register(GameDependencies.Create, Create);
    }

    private static IGame Create(object[] args)
    {
        if (args.Length != 1 || args[0] is not string id)
        {
            throw new ArgumentException("A game requires its identifier.");
        }
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        var context = RegisterIoCDependencyGameWorldFactory.Create(id);
        var scope = new GameScope(Ioc.Resolve<object>("IoC.Scope.Create"));
        using (scope.Enter())
        {
            new RegisterIoCDependencyGameWorld(context).Execute();
        }
        return new Game(id, Ioc.Resolve<IGameQueue>(GameDependencies.Queue), scope, Ioc.Resolve<IQuantum>(GameDependencies.Quantum));
    }
}
