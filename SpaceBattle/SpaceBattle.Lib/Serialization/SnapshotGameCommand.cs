using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

public class SnapshotGameCommand : ICommand
{
    private readonly IGame _game;
    private readonly Func<IGameItemStorage> _storage;
    private readonly IItemSerializer _items;
    private readonly ICommandSnapshotWriter _commands;
    private readonly Action<string> _sink;

    public SnapshotGameCommand(IGame game, Func<IGameItemStorage> storage, IItemSerializer items,
        CommandJsonSerializer commands, Action<string> sink)
        : this(game, storage, items, (ICommandSnapshotWriter)commands, sink)
    {
    }

    public SnapshotGameCommand(IGame game, Func<IGameItemStorage> storage, IItemSerializer items,
        ICommandSnapshotWriter commands, Action<string> sink)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentNullException.ThrowIfNull(sink);
        _game = game;
        _storage = storage;
        _items = items;
        _commands = commands;
        _sink = sink;
    }

    internal Func<IGame, JsonObject?>? SaveExtensions { get; init; }
    internal Func<JsonObject, string> WriteDocument { get; init; } = snapshot => snapshot.ToJsonString();

    public void Execute()
    {
        // A control command can snapshot a restored game before its first scheduled turn.
        foreach (var restoration in _game.Pending.OfType<RestoreGameStateCommand>()) restoration.Execute();
        var snapshot = new JsonObject
        {
            ["gameId"] = _game.Id,
            ["items"] = new JsonArray(_storage().GetSnapshot().Select(item => (JsonNode?)_items.Write(item)).ToArray()),
            ["commands"] = new JsonArray(_game.Pending.Where(command => command is not ITransientGameCommand)
                .Select(command => (JsonNode?)_commands.Write(command)).ToArray()),
        };
        if (SaveExtensions?.Invoke(_game) is { Count: > 0 } extensions)
            snapshot["extensions"] = extensions;

        _sink(WriteDocument(snapshot));
    }
}
