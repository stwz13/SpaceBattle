namespace SpaceBattle.Lib;

internal sealed class ThreadErrorShutdown(IManagedGameRegistry games, IServerThreadControl server)
{
    private readonly IManagedGameRegistry _games = games ?? throw new ArgumentNullException(nameof(games));
    private readonly IServerThreadControl _server = server ?? throw new ArgumentNullException(nameof(server));

    public bool Stop(IServerThread thread)
    {
        foreach (var game in _games.Games.Where(game => ReferenceEquals(game.Thread, thread)))
            game.StopForError();
        _server.StopThread(thread);
        return false;
    }
}
