using App;

namespace SpaceBattle.Lib;

public class RegisterIoCDependencyBattleContextFactory : ICommand
{
    internal IBattleContextFactory? Factory { get; init; }

    public void Execute() => Ioc.Resolve<App.ICommand>("IoC.Register", BattleContextDependencies.Factory,
        (object[] args) => Factory ?? new BattleContextFactory()).Execute();
}
