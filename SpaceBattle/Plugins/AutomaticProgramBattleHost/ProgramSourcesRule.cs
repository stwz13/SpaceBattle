using System.Text.Json;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

internal sealed class ProgramSourcesRule(bool programOnly) : IRosterGameRuleParameter
{
    private readonly IAutomaticRosterPolicy _roster = new DuelRosterPolicy();
    private readonly Dictionary<string, IRegisteredOrderSource> _external = new(StringComparer.Ordinal);
    private const string Human = "human";
    private const string Bot = "bot";

    public ProgramSourcesRule(bool programOnly, IAutomaticRosterPolicy roster,
        IEnumerable<IRegisteredOrderSource> sources) : this(programOnly)
    {
        _roster = roster;
        foreach (var source in sources)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(source.Name);
            if (source.Name is Human or Bot) throw new ArgumentException("Reserved order source.");
            _external.Add(source.Name, source);
        }
    }

    internal const string Parameter = "Programs.Sources";
    public string Name => Parameter;
    public void Validate(JsonElement value)
    {
        var assignments = Read(value);
        _roster.Validate(assignments.Keys);
        if (assignments.Values.Any(source => source is not (Human or Bot) && !_external.ContainsKey(source)))
            throw new ArgumentException("Unknown order source.");
        if (assignments.Values.All(source => source == Human))
            throw new ArgumentException("At least one automatic order source is required.");
        if (assignments.ContainsValue(Human) && programOnly)
            throw new ArgumentException("This server is configured for program-only battles.");
    }

    public void ValidateRoster(JsonElement value, IReadOnlyList<string> participants)
    {
        Validate(value);
        if (!Read(value).Keys.ToHashSet(StringComparer.Ordinal).SetEquals(participants))
            throw new ArgumentException("Programs.Sources must match the game roster.");
    }

    public void Install(JsonElement value)
    {
        var configuration = RegisterIoCDependencyGamePlugins.ReadConfiguration();
        if (!AutomaticProgramBattleRule.IsEnabled(configuration.Rules)
            || !configuration.Rules!.Plugins.Contains(AutomaticProgramBattleMechanic.Package))
            throw new InvalidOperationException("Programs.Sources requires automatic-program-battle-v1 and Programs.Automatic.");
        ValidateRoster(value, configuration.Participants);
    }

    internal static string[] Humans(GameActionRules? rules) =>
        rules?.Parameters.TryGetValue(Parameter, out var value) == true
            ? Read(value).Where(entry => entry.Value == Human).Select(entry => entry.Key).ToArray()
            : [];

    internal IReadOnlyDictionary<string, IOrderSource> External(GameActionRules? rules)
    {
        if (rules is null || !rules.Parameters.TryGetValue(Parameter, out var value))
            return new Dictionary<string, IOrderSource>();
        Validate(value);
        return Read(value).Where(pair => _external.ContainsKey(pair.Value))
            .ToDictionary(pair => pair.Key, pair => (IOrderSource)_external[pair.Value], StringComparer.Ordinal);
    }

    internal static IEnumerable<string> Uploads(GameActionRules? rules, IReadOnlyList<string> participants) =>
        rules?.Parameters.TryGetValue(Parameter, out var value) == true
            ? Read(value).Where(pair => pair.Value == Bot).Select(pair => pair.Key)
            : participants;

    private static Dictionary<string, string> Read(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object)
            throw new ArgumentException("Programs.Sources must be an object.");
        var sources = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in value.EnumerateObject())
        {
            var source = entry.Value.ValueKind == JsonValueKind.String ? entry.Value.GetString() : null;
            if (string.IsNullOrWhiteSpace(source) || !sources.TryAdd(entry.Name, source))
                throw new ArgumentException("Expected a unique player and a source name.");
        }

        return sources;
    }
}
