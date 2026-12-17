using System.Text.Json;
using System.Text.Json.Nodes;
using SpaceBattle.Lib;

namespace SpaceBattle.Modules;

internal sealed class MatchState<T> where T : class
{
    private readonly HashSet<string> _players;
    private JsonNode _committed;

    public MatchState(IReadOnlyList<string> players, Func<IReadOnlyList<string>, T> create)
    {
        _players = new(players, StringComparer.Ordinal);
        _committed = Encode(create(Array.AsReadOnly(players.ToArray())));
    }

    private static JsonNode Encode(T state) => JsonSerializer.SerializeToNode(state, JsonSerializerOptions.Web)
        ?? throw new FormatException("Missing match state.");

    private static T Decode(JsonNode state) => state.Deserialize<T>(JsonSerializerOptions.Web)
        ?? throw new FormatException("Invalid match state.");

    public T For(string player) => _players.Contains(player) ? Decode(_committed) : throw new UnauthorizedAccessException();
    public JsonNode Save() => _committed.DeepClone();
    public void Restore(JsonNode data) => _committed = Encode(Decode(data));

    public void Commit(T draft, ITransactionUndo? undo)
    {
        var next = Encode(draft);
        var previous = _committed;
        undo?.Record(() => _committed = previous);
        _committed = next;
    }
}
