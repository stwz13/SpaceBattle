namespace SpaceBattle.Lib;

internal sealed class GameRunnerFactory : IGameRunnerFactory
{
    public IGameRunner Create(IGame game, ICommandTarget thread, Func<bool>? canRun) =>
        new GameRunner(game, thread, canRun);
}
