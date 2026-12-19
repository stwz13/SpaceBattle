using ICommand = Platform.Runtime.ICommand;
using App;

namespace SpaceBattle.Lib;

public class RegisterIoCDependencyGameRunner : ICommand
{
    internal IGameRunnerFactory Factory { get; init; } = new GameRunnerFactory();

    public void Execute()
    {
        Register(GameDependencies.Runner, args => args switch
        {
            [IGame game, IServerThread thread] => Factory.Create(game, thread, null),
            [IGame game, IServerThread thread, Func<bool> canRun] => Factory.Create(game, thread, canRun),
            _ => throw new ArgumentException("A game runner requires a game and the server thread it runs on.")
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
