using App;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

internal static class GameActionRulesSnapshot
{
    public static void Enable(GameActionRules rules, IReadOnlyList<string>? participants,
        IBattleProgressTracker? progress, BattleMovementHistory? movement)
    {
        var battleRules = progress is null ? null : Ioc.Resolve<Func<JsonObject>>(BattleRuleDependencies.Save);
        var tickRules = progress is null ? null : Ioc.Resolve<Func<JsonObject?>>(RegisterIoCDependencyBattleTickRules.Save);
        var tickElapsed = progress is null ? null : Ioc.Resolve<Func<TimeSpan?>>(RegisterIoCDependencyBattleTickRules.SaveElapsed);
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
                if (progress is BattleExecutionProgress { Failed: true })
                    extensions["actionRules"]!["battleProgress"]!["Failed"] = true;
                if (battleRules?.Invoke() is { Count: > 0 } savedRules)
                    extensions["actionRules"]!["battleRules"] = savedRules;
                if (tickRules?.Invoke() is { } savedTickRules)
                    extensions["actionRules"]!["tickRules"] = savedTickRules;
                if (tickElapsed?.Invoke() is { } elapsed)
                    extensions["actionRules"]!["tickRuleElapsed"] = JsonSerializer.SerializeToNode(elapsed);
                if (movement is not null)
                {
                    var state = movement.Save();
                    extensions["actionRules"]!["movementSegments"] = JsonSerializer.SerializeToNode(state.Segments);
                    extensions["actionRules"]!["activeMovement"] = JsonSerializer.SerializeToNode(state.Active);
                    extensions["actionRules"]!["projectileAges"] = JsonSerializer.SerializeToNode(state.ProjectileAges);
                }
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
        if (rules["battleRules"] is { } savedRules)
        {
            if (savedRules is not JsonObject state || simulation is null || participants is not { Length: 2 })
                throw new FormatException("Expected rule state for an active battle simulation.");
            IoCRegistrar.Register(BattleRuleDependencies.Restored, _ => state);
        }
        rules.Remove("battleRules");
        var tickRules = rules["tickRules"]?.AsObject();
        rules.Remove("tickRules");
        if (rules["tickRuleElapsed"]?.Deserialize<TimeSpan>() is { } elapsed)
            IoCRegistrar.Register(RegisterIoCDependencyBattleTickRules.RestoredElapsed, _ => elapsed);
        rules.Remove("tickRuleElapsed");
        var movements = rules["movementSegments"]?.Deserialize<SavedMovement[]>();
        rules.Remove("movementSegments");
        var activeMovement = rules["activeMovement"]?.Deserialize<string[]>();
        rules.Remove("activeMovement");
        var projectileAges = rules["projectileAges"]?.Deserialize<Dictionary<string, int>>();
        rules.Remove("projectileAges");
        var motion = new SavedBattleMotion(movements ?? [], activeMovement ?? [], projectileAges ?? []);
        var input = Ioc.Resolve<IGameInputFacade>(GameInputDependencies.Facade);
        var history = GameRulesComposition.Install(GameInputCompatibility.ToRules(input.ReadRules(rules.ToJsonString())), catalog, participants, contextOrders,
            simulation, progress, motion, tickRules);
        if (history is not null)
            Ioc.Resolve<ICommandReceiver>(SerializationDependencies.AfterRestoreItems).Receive(new CallbackCommand(history.Restore));
    }
}
