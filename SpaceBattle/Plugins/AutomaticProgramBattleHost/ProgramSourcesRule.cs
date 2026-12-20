using System.Text.Json;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

internal sealed class ProgramSourcesRule(bool programOnly) : IRosterGameRuleParameter
{
    internal const string Parameter = "Programs.Sources";
    public string Name => Parameter;
    public void Validate(JsonElement value)
    {
        if (Read(value).ContainsValue("human") && programOnly)
            throw new ArgumentException("This server is configured for program-only battles.");
    }

    public void ValidateRoster(JsonElement value, IReadOnlyList<string> participants)
    {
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
            ? Read(value).Where(entry => entry.Value == "human").Select(entry => entry.Key).ToArray()
            : [];

    private static Dictionary<string, string> Read(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object)
            throw new ArgumentException("Programs.Sources must be an object.");
        var sources = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in value.EnumerateObject())
        {
            var source = entry.Value.ValueKind == JsonValueKind.String ? entry.Value.GetString() : null;
            if (source is not ("human" or "bot") || !sources.TryAdd(entry.Name, source))
                throw new ArgumentException("Each player source must be human or bot.");
        }
        if (sources.Count != 2 || !sources.ContainsValue("bot"))
            throw new ArgumentException("Select sources for two players, including at least one bot.");
        return sources;
    }
}
