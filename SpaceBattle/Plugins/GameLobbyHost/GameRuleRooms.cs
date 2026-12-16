using System.Collections.Concurrent;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public sealed class GameRuleRooms(Func<string, IEnumerable<string>, IGameRulesRoom> createRoom) : IGameRuleRooms, IGameRoomCleanup, IGameStartBinding
{
    private readonly Func<string, IEnumerable<string>, IGameRulesRoom> _createRoom =
        createRoom ?? throw new ArgumentNullException(nameof(createRoom));
    private readonly ConcurrentDictionary<string, IGameRulesRoom> _rooms = new(StringComparer.Ordinal);
    private Action<IConfirmedGameStart, string, long>? _start;

    public GameRuleRooms(GameRuleParameterCatalog parameters)
        : this((id, participants) => new GameRulesLobby(id, participants, parameters)) { }

    void IGameStartBinding.Bind(Action<IConfirmedGameStart, string, long> start) =>
        _start = start ?? throw new ArgumentNullException(nameof(start));

    public void Forget(string id) => _rooms.TryRemove(id, out _);

    public void Create(string id, string player, string[] participants)
    {
        ArgumentNullException.ThrowIfNull(participants);
        if (!participants.Contains(player, StringComparer.Ordinal))
            throw new UnauthorizedAccessException("The proposing player must be a participant.");
        var room = _createRoom(id, participants);
        if (!_rooms.TryAdd(id, room)) throw new InvalidOperationException("The lobby already exists.");
    }

    public IGameRulesLobby Find(string id) => GetRoom(id);

    private IGameRulesRoom GetRoom(string id) => _rooms.TryGetValue(id, out var room)
        ? room : throw new KeyNotFoundException("Unknown lobby.");

    public void Start(string id, string player, long revision) =>
        (_start ?? throw new InvalidOperationException("Game actions are not configured."))(GetRoom(id), player, revision);
}
