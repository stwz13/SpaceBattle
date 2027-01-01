using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

public class RestoreItemsCommand : ICommand
{
    private readonly Func<IEnumerable<(string Id, IEnumerable<KeyValuePair<string, object>> Properties)>> _read;
    private readonly Func<IGameItemStorage> _storage;
    private readonly IGameItemFactory _factory;

    public RestoreItemsCommand(JsonArray items, Func<IGameItemStorage> storage, IItemSerializer serializer, IGameItemFactory factory)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(serializer);
        ArgumentNullException.ThrowIfNull(factory);
        _storage = storage;
        _factory = factory;
        _read = () => items.Select(node => node!.AsObject())
            .Select(node => (node["id"]!.GetValue<string>(), (IEnumerable<KeyValuePair<string, object>>)serializer.Read(node)));
    }

    internal RestoreItemsCommand(IReadOnlyList<GameItemInput> items, Func<IGameItemStorage> storage,
        IGameItemFactory factory, IItemSerializer serializer)
    {
        _storage = storage;
        _factory = factory;
        _read = () => items.Select(item => (item.Id, (IEnumerable<KeyValuePair<string, object>>)serializer.Read(new JsonObject
        {
            ["id"] = item.Id,
            ["kind"] = item.Kind,
            ["properties"] = GameInputCompatibility.ToNode(item.Properties)
        })));
    }

    public void Execute()
    {
        var restored = _read().ToDictionary(item => item.Id, item => _factory.Create(item.Properties), StringComparer.Ordinal);
        var target = _storage();
        foreach (var (id, item) in restored) target.Add(id, item);
    }
}
