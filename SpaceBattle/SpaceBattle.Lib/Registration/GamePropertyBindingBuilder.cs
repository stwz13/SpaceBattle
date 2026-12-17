namespace SpaceBattle.Lib;

internal sealed class GamePropertyBindingBuilder
{
    private readonly Dictionary<string, (Func<IGameItem, object> Read, bool IsDefault)> _bindings = new(StringComparer.Ordinal);

    public void Add(string kind, Func<IGameItem, object> read, bool isDefault)
    {
        if (_bindings.TryGetValue(kind, out var existing))
        {
            if (existing.IsDefault == isDefault)
                throw new ArgumentException($"Duplicate property binding for '{kind}'.");
            if (isDefault) return;
        }
        _bindings[kind] = (read, isDefault);
    }

    public Func<string, Func<IGameItem, object>?> Build()
    {
        var readers = _bindings.ToDictionary(pair => pair.Key, pair => pair.Value.Read, StringComparer.Ordinal);
        var fallback = readers.GetValueOrDefault(string.Empty);
        return kind => readers.GetValueOrDefault(kind, fallback);
    }
}
