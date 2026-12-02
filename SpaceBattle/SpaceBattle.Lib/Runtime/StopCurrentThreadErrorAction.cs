namespace SpaceBattle.Lib;

public sealed class StopCurrentThreadErrorAction(IManagedGameRegistry games, IServerThreadCatalog threads,
    IServerThreadControl server) : IErrorAction
{
    private readonly ThreadErrorShutdown _shutdown = new(games, server);

    public bool Apply(string gameId)
    {
        var current = threads.Threads.Single(member => member.Thread.ThreadId == Environment.CurrentManagedThreadId).Thread;
        return _shutdown.Stop(current);
    }
}
