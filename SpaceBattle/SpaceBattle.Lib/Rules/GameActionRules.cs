using System.Collections.ObjectModel;
using System.Text.Json;

namespace SpaceBattle.Lib;

public sealed class GameActionRules
{
    public GameActionRules(IReadOnlyDictionary<string, string[]> actions,
        IReadOnlyDictionary<string, JsonElement>? parameters = null, IEnumerable<string>? plugins = null,
        IEnumerable<string>? availableActions = null)
    {
        ArgumentNullException.ThrowIfNull(actions);
        var definitions = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        foreach (var (action, steps) in actions)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(action);
            if (steps is null || steps.Length == 0 || steps.Any(string.IsNullOrWhiteSpace))
                throw new ArgumentException($"Action '{action}' requires named command steps.", nameof(actions));
            definitions.Add(action, Array.AsReadOnly(steps.ToArray()));
        }
        Actions = new ReadOnlyDictionary<string, IReadOnlyList<string>>(definitions);
        var values = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var (name, value) in parameters ?? new Dictionary<string, JsonElement>())
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            values.Add(name, value.Clone());
        }
        Parameters = new ReadOnlyDictionary<string, JsonElement>(values);
        Plugins = Names(plugins ?? [], nameof(plugins));
        AvailableActions = availableActions is null ? null : Names(availableActions, nameof(availableActions));
    }

    public IReadOnlyDictionary<string, IReadOnlyList<string>> Actions { get; }
    public IReadOnlyDictionary<string, JsonElement> Parameters { get; }
    public IReadOnlyList<string> Plugins { get; }
    public IReadOnlyList<string>? AvailableActions { get; }

    private static IReadOnlyList<string> Names(IEnumerable<string> source, string parameter)
    {
        var names = source.ToArray();
        if (names.Any(string.IsNullOrWhiteSpace) || names.Distinct(StringComparer.Ordinal).Count() != names.Length)
            throw new ArgumentException("Names must be nonempty and unique.", parameter);
        return Array.AsReadOnly(names);
    }
}
