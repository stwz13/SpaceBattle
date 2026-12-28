using ICommand = Platform.Runtime.ICommand;
using App;

namespace SpaceBattle.Lib;

public class RegisterIoCDependencyGameRunner : ICommand
{
    internal IGameRunnerFactory Factory { get; init; } = new GameRunnerFactory();

    public void Execute()
    {
        Register(GameDependencies.Runner, args =>
        {
            if (args is [IGame game, ICommandTarget thread, Func<bool> canRun])
                return Factory.Create(game, thread, canRun);
            return args is [IGame legacyGame, ICommandTarget legacyThread] ? Factory.Create(legacyGame, legacyThread, null)
                : throw new ArgumentException("A game runner requires a game and the server thread it runs on.");
        });
        Register(GameDependencies.Post, args =>
        {
            if (args.Length != 2 || args[0] is not IGameRunner runner || args[1] is not global::Platform.Runtime.ICommand command)
            {
                throw new ArgumentException("Posting requires a game runner and the command to post.");
            }
            return new PostToGameCommand(runner, command);
        });
    }

    private static void Register(string key, Func<object[], object> strategy) =>
        Ioc.Resolve<App.ICommand>("IoC.Register", key, strategy).Execute();
}
