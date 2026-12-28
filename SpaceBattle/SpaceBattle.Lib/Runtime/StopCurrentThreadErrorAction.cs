namespace SpaceBattle.Lib;

public sealed class StopCurrentThreadErrorAction(IManagedGameRegistry games, ITargetCatalog threads,
    ITargetControl server) : IErrorAction
{
    private readonly ThreadErrorShutdown _shutdown = new(games, server);

    public bool Apply(string gameId)
    {
        var current = threads.Targets.Single(member => member.Thread.ThreadId == Environment.CurrentManagedThreadId).Thread;
        return _shutdown.Stop(current);
    }
}
