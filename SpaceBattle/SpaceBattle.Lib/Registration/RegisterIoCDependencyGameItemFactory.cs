using ICommand = Platform.Runtime.ICommand;
using App;

namespace SpaceBattle.Lib;

public class RegisterIoCDependencyGameItemFactory : ICommand
{
    internal IGameItemFactory? Factory { get; init; }

    public void Execute() => Ioc.Resolve<App.ICommand>("IoC.Register", GameItemFactoryDependencies.Factory,
        (object[] args) => Factory ?? new GameItemFactory()).Execute();
}
