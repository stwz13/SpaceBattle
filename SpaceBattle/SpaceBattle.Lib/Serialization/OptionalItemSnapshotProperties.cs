using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

internal sealed class OptionalItemSnapshotProperties(IValueCodec codec, IReadOnlyDictionary<string, string[]> fields)
{
    private readonly IValueCodec _codec = codec ?? throw new ArgumentNullException(nameof(codec));
    private readonly IReadOnlyDictionary<string, string[]> _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public void Apply(IGameItem item, JsonObject snapshot)
    {
        var kind = snapshot["kind"]!.GetValue<string>();
        if (!_fields.TryGetValue(kind, out var names)) return;
        var properties = snapshot["properties"]!.AsObject();
        foreach (var name in names.Where(name => !properties.ContainsKey(name)))
        {
            object value;
            try { value = item.GetProperty(name); }
            catch (KeyNotFoundException) { continue; }
            properties.Add(name, _codec.Encode(value));
        }
    }
}
