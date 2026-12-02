namespace SpaceBattle.Lib;

public sealed class StopThreadErrorAction(IManagedGameRegistry games, IServerThreadControl server) : IErrorAction
{
    private readonly ThreadErrorShutdown _shutdown = new(games, server);

    public bool Apply(string gameId) => _shutdown.Stop(games.FindManaged(gameId).Thread);
}
