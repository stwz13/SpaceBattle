using System.Text.Json;
using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

internal static class GameActionRulesSnapshot
{
    private const string Section = "actionRules";
    private static readonly string[] RuleFields = ["actions", "parameters", "plugins", "availableActions"];

    internal static JsonObject Write(IReadOnlyList<string> participants)
    {
        var current = RegisterIoCDependencyGamePlugins.CurrentRules()!;
        var section = JsonSerializer.SerializeToNode(new { actions = current.Actions, parameters = current.Parameters })!.AsObject();
        if (current.Plugins.Count > 0) section["plugins"] = JsonSerializer.SerializeToNode(current.Plugins);
        if (current.AvailableActions is not null)
            section["availableActions"] = JsonSerializer.SerializeToNode(current.AvailableActions);
        if (participants.Count > 0)
            section["fleetParticipants"] = JsonSerializer.SerializeToNode(participants);
        return section;
    }

    public static void Enable(IReadOnlyList<string> participants) =>
        RegisterIoCDependencyGameSnapshotExtension.RegisterSave(Section, () => Write(participants));

    internal static void RegisterRestore(Action<GameActionRules, IReadOnlyList<string>> restore) =>
        RegisterIoCDependencyGameSnapshotExtension.RegisterRestore(Section, node =>
            node is JsonObject data ? new CallbackCommand(() =>
            {
                var participants = data["fleetParticipants"]?.Deserialize<string[]>() ?? [];
                if (data.Any(field => field.Key != "fleetParticipants" && !RuleFields.Contains(field.Key)))
                    throw new FormatException("Unexpected fields in the game rules snapshot.");
                var rules = new JsonObject();
                foreach (var name in RuleFields)
                    if (data.TryGetPropertyValue(name, out var value)) rules[name] = value?.DeepClone();
                var input = App.Ioc.Resolve<IGameInputFacade>(GameInputDependencies.Facade);
                restore(GameInputCompatibility.ToRules(input.ReadRules(rules.ToJsonString())), participants);
            }) : throw new FormatException("Expected an action rules object."), priority: -2);
}
