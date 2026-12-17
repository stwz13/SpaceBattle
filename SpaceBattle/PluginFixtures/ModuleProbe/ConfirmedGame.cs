using SpaceBattle.Lib;

internal sealed class ConfirmedGame : IConfirmedGameStart, IGameParticipants
{
    public string GameId => "probe";
    public IReadOnlyList<string> Participants { get; } = ["alice"];
    public IManagedGameHost Start(string playerId, long revision, Func<GameActionRules, IManagedGameHost> start)
    {
        if (playerId != Participants.Single() || revision != 1) throw new UnauthorizedAccessException();
        return start(new GameActionRules(new Dictionary<string, string[]>(), plugins: ["lamp"]));
    }
}
