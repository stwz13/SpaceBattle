using SpaceBattle.Http;

namespace SpaceBattle.Plugins.PlayerMatchmaking;

internal interface IMatchLobbyFactory
{
    // Returns the ID of the new lobby. A failed call must leave no lobby behind.
    string Create(string first, string second);
}

internal sealed class MatchLobbyFactory(IGameRuleRooms rooms, Action<string, string, string> grant) : IMatchLobbyFactory
{
    private readonly IGameRuleRooms _rooms = rooms ?? throw new ArgumentNullException(nameof(rooms));
    private readonly Action<string, string, string> _grant = grant ?? throw new ArgumentNullException(nameof(grant));

    public string Create(string first, string second)
    {
        var id = $"match-{Guid.NewGuid():N}";
        _rooms.Create(id, first, [first, second]);
        _grant(id, first, second);
        return id;
    }
}
