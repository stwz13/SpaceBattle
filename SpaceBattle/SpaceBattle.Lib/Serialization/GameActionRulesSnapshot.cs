using App;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

internal static class GameActionRulesSnapshot
{
    private const string Section = "actionRules";

    public static void Enable(GameActionRules rules, IReadOnlyList<string>? participants,
        IBattleProgressTracker? progress, IBattleFailureState? failure, BattleMovementHistory? movement)
    {
        var battleRules = progress is null ? null : Ioc.Resolve<Func<JsonObject>>(BattleRuleDependencies.Save);
        var tickRules = progress is null ? null : Ioc.Resolve<Func<JsonObject?>>(RegisterIoCDependencyBattleTickRules.Save);
        var tickElapsed = progress is null ? null : Ioc.Resolve<Func<TimeSpan?>>(RegisterIoCDependencyBattleTickRules.SaveElapsed);
        RegisterIoCDependencyGameSnapshotExtension.RegisterSave(Section, () =>
        {
            var section = JsonSerializer.SerializeToNode(new { actions = rules.Actions, parameters = rules.Parameters })!.AsObject();
            if (participants is not null)
                section["fleetParticipants"] = JsonSerializer.SerializeToNode(participants);
            if (progress is not null)
                section["battleProgress"] = JsonSerializer.SerializeToNode(progress.Current);
            if (progress is not null && failure?.Failed == true)
                section["battleProgress"]!["Failed"] = true;
            if (battleRules?.Invoke() is { Count: > 0 } savedRules)
                section["battleRules"] = savedRules;
            if (tickRules?.Invoke() is { } savedTickRules)
                section["tickRules"] = savedTickRules;
            if (tickElapsed?.Invoke() is { } elapsed)
                section["tickRuleElapsed"] = JsonSerializer.SerializeToNode(elapsed);
            if (movement is not null)
            {
                var state = movement.Save();
                section["movementSegments"] = JsonSerializer.SerializeToNode(state.Segments);
                section["activeMovement"] = JsonSerializer.SerializeToNode(state.Active);
                section["projectileAges"] = JsonSerializer.SerializeToNode(state.ProjectileAges);
            }
            return section;
        });
    }

    internal static void RegisterRestore(IGameRuleInstallation installation, IReadOnlyCollection<string> contextOrders,
        BattleSimulationModule? simulation) =>
        RegisterIoCDependencyGameSnapshotExtension.RegisterRestore(Section, node =>
            node is JsonObject data ? new CallbackCommand(() =>
                Restore(data, installation, contextOrders, simulation))
                : throw new FormatException("Expected an action rules object."), priority: -2);

    private static void Restore(JsonObject data, IGameRuleInstallation installation, IReadOnlyCollection<string> contextOrders,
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
        var history = GameRulesComposition.Install(GameInputCompatibility.ToRules(input.ReadRules(rules.ToJsonString())), installation, participants, contextOrders,
            simulation, progress, motion, tickRules);
        if (history is not null)
            Ioc.Resolve<ICommandReceiver>(SerializationDependencies.AfterRestoreItems).Receive(new CallbackCommand(history.Restore));
    }
}
