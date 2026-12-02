namespace SpaceBattle.Lib;

public interface IGameRunnerFactory
{
    IGameRunner Create(IGame game, IServerThread thread, Func<bool>? canRun);
}
