namespace SpaceBattle.Lib;

internal sealed class ThreadErrorShutdown(IManagedGameRegistry games, ITargetControl server)
{
    private readonly IManagedGameRegistry _games = games ?? throw new ArgumentNullException(nameof(games));
    private readonly ITargetControl _server = server ?? throw new ArgumentNullException(nameof(server));

    public bool Stop(ICommandTarget thread)
    {
        foreach (var game in _games.Games.Where(game => ReferenceEquals(game.Thread, thread)))
            game.StopForError();
        _server.StopTarget(thread);
        return false;
    }
}
