namespace SpaceBattle.Lib;

internal sealed class GamePropertyBindingBuilder
{
    private readonly Dictionary<string, (Func<IGameItem, object> Read, bool IsDefault)> _bindings = new(StringComparer.Ordinal);

    public void Add(string kind, Func<IGameItem, object> read, bool isDefault)
    {
        var binding = (Read: read, IsDefault: isDefault);
        if (_bindings.TryAdd(kind, binding)) return;
        if (_bindings[kind].IsDefault == isDefault)
            throw new ArgumentException($"Duplicate property binding for '{kind}'.");
        if (isDefault) return;
        _bindings[kind] = binding;
    }

    public Func<string, Func<IGameItem, object>?> Build()
    {
        var readers = _bindings.ToDictionary(pair => pair.Key, pair => pair.Value.Read, StringComparer.Ordinal);
        var fallback = readers.GetValueOrDefault(string.Empty);
        return kind => readers.TryGetValue(kind, out var read) ? read : fallback;
    }
}
