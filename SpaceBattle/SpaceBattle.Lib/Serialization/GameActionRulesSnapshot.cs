using App;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

internal static class GameActionRulesSnapshot
{
    public static void Enable(GameActionRules rules, IReadOnlyList<string>? participants, IBattleProgressTracker? progress)
    {
        var movement = progress is null ? null : Ioc.Resolve<BattleMovementHistory>(BattleMovementHistory.Dependency);
        var timing = progress is null ? null : Ioc.Resolve<Func<BattleTimingSnapshot>>(BattleTimingDependencies.Save);
        var tickRules = progress is null ? null : Ioc.Resolve<Func<JsonObject?>>(RegisterIoCDependencyBattleTickRules.Save);
        var parent = new GameScope(Ioc.Resolve<object>("IoC.Scope.Parent"));
        IoCRegistrar.Register(SerializationDependencies.Snapshot, args =>
        {
            if (args is not [IGame game, Action<string> sink])
                throw new ArgumentException("A snapshot requires a game and a receiver.");
            Action<string> save = json =>
            {
                var snapshot = JsonNode.Parse(json)!.AsObject();
                var extensions = snapshot["extensions"]?.AsObject() ?? new JsonObject();
                extensions["actionRules"] = JsonSerializer.SerializeToNode(new { actions = rules.Actions, parameters = rules.Parameters });
                if (participants is not null)
                    extensions["actionRules"]!["fleetParticipants"] = JsonSerializer.SerializeToNode(participants);
                if (progress is not null)
                    extensions["actionRules"]!["battleProgress"] = JsonSerializer.SerializeToNode(progress.Current);
                if (progress is BattleProgressTracker { Failed: true })
                    extensions["actionRules"]!["battleProgress"]!["Failed"] = true;
                if (timing is not null)
                    extensions["actionRules"]!["battleTiming"] = JsonSerializer.SerializeToNode(timing());
                if (tickRules?.Invoke() is { } states)
                    extensions["actionRules"]!["tickRules"] = states;
                if (movement is not null)
                    extensions["actionRules"]!["movementSegments"] = JsonSerializer.SerializeToNode(movement.Save());
                if (snapshot["extensions"] is null) snapshot["extensions"] = extensions;
                sink(snapshot.ToJsonString());
            };
            return ScopeExecution.InScope(parent, () =>
                Ioc.Resolve<ICommand>(SerializationDependencies.Snapshot, game, save));
        });
    }

    internal static void RegisterRestore(GameRuleParameterCatalog catalog, IReadOnlyCollection<string> contextOrders,
        BattleSimulationModule? simulation) =>
        IoCRegistrar.Register(GameSnapshotExtensions.RestoreKey("actionRules"), args =>
            args is [JsonObject data] ? new CallbackCommand(() =>
                Restore(data, catalog, contextOrders, simulation))
                : throw new FormatException("Expected an action rules object."));

    private static void Restore(JsonObject data, GameRuleParameterCatalog catalog, IReadOnlyCollection<string> contextOrders,
        BattleSimulationModule? simulation)
    {
        var rules = data.DeepClone().AsObject();
        var participants = rules["fleetParticipants"]?.Deserialize<string[]>();
        rules.Remove("fleetParticipants");
        var progress = rules["battleProgress"]?.Deserialize<BattleProgress>();
        if (rules["battleProgress"]?["Failed"]?.GetValue<bool>() == true)
            IoCRegistrar.Register(BattleExecution.RestoredFailure, _ => true);
        rules.Remove("battleProgress");
        var timing = rules["battleTiming"]?.Deserialize<BattleTimingSnapshot>();
        rules.Remove("battleTiming");
        if (timing is not null)
            IoCRegistrar.Register(BattleTimingDependencies.Restored, _ => (Func<BattleTimingSnapshot?>)(() => timing));
        var movements = rules["movementSegments"]?.Deserialize<SavedMovement[]>();
        rules.Remove("movementSegments");
        if (rules["tickRules"] is JsonObject tickRules)
        {
            rules.Remove("tickRules");
            GameRulesComposition.Install(GameRulesJson.Read(JsonSerializer.SerializeToElement(rules)), catalog, participants, contextOrders,
                simulation, progress, movements, tickRules);
            return;
        }
        GameRulesComposition.Install(GameRulesJson.Read(JsonSerializer.SerializeToElement(rules)), catalog, participants, contextOrders,
            simulation, progress, movements);
    }
}
