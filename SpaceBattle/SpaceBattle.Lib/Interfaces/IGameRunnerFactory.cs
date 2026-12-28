namespace SpaceBattle.Lib;

public interface IGameRunnerFactory
{
    IGameRunner Create(IGame game, ICommandTarget thread, Func<bool>? canRun);
}
