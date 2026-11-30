using System.Collections.ObjectModel;
using System.Text.Json;

namespace SpaceBattle.Lib;

internal sealed class StateSections<T>
{
    private readonly IReadOnlyDictionary<string, IStateSectionProvider<T>> _providers;

    public StateSections(IEnumerable<IStateSectionProvider<T>> providers)
    {
        ArgumentNullException.ThrowIfNull(providers);
        _providers = providers.ToDictionary(provider =>
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(provider.Name);
            return provider.Name;
        }, StringComparer.Ordinal);
    }

    public bool HasProviders => _providers.Count != 0;

    public IReadOnlyDictionary<string, JsonElement>? Read(T source)
    {
        var sections = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var (name, provider) in _providers)
        {
            if (provider.Read(source) is { ValueKind: not JsonValueKind.Undefined } value)
                sections.Add(name, value.Clone());
        }
        return sections.Count == 0 ? null : new ReadOnlyDictionary<string, JsonElement>(sections);
    }
}
