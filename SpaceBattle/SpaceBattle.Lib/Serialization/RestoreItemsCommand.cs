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

    internal RestoreItemsCommand(IReadOnlyList<GameItemInput> items, Func<IGameItemStorage> storage, IGameItemFactory factory,
        Func<GameItemInput, IEnumerable<KeyValuePair<string, object>>> decode)
    {
        _storage = storage;
        _factory = factory;
        _read = () => items.Select(item => (item.Id, decode(item)
            .Append(KeyValuePair.Create(SerializationDependencies.IdProperty, (object)item.Id))
            .Append(KeyValuePair.Create(SerializationDependencies.KindProperty, (object)item.Kind))));
    }

    public void Execute()
    {
        var restored = _read().ToDictionary(item => item.Id, item => _factory.Create(item.Properties), StringComparer.Ordinal);
        var target = _storage();
        foreach (var (id, item) in restored) target.Add(id, item);
    }
}
