namespace SpaceBattle.Lib;

public class RegisterIoCDependencyBattleContextFactory : ICommand
{
    public void Execute() => new RegisterIoCDependencyGameWorldFactory(
        new LegacyWorldFactory(new BattleContextFactory())).Execute();
}
