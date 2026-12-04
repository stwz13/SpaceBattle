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
        RegisterIoCDependencyGameSnapshotExtension.RegisterSave(Section, () =>
        {
            var current = RegisterIoCDependencyGamePlugins.CurrentRules() ?? rules;
            var section = JsonSerializer.SerializeToNode(new { actions = current.Actions, parameters = current.Parameters })!.AsObject();
            if (current.Plugins.Count > 0) section["plugins"] = JsonSerializer.SerializeToNode(current.Plugins);
            if (current.AvailableActions is not null)
                section["availableActions"] = JsonSerializer.SerializeToNode(current.AvailableActions);
            if (participants is not null)
                section["fleetParticipants"] = JsonSerializer.SerializeToNode(participants);
            if (progress is not null)
                section["battleProgress"] = JsonSerializer.SerializeToNode(progress.Current);
            if (progress is not null && failure?.Failed == true)
                section["battleProgress"]!["Failed"] = true;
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
        var mechanics = BattleMechanicSnapshot.ReadLegacy(rules);
        if (mechanics.Count > 0 && (simulation is null || participants is not { Length: 2 }))
            throw new FormatException("Expected rule state for an active battle simulation.");
        var movements = rules["movementSegments"]?.Deserialize<SavedMovement[]>();
        rules.Remove("movementSegments");
        var activeMovement = rules["activeMovement"]?.Deserialize<string[]>();
        rules.Remove("activeMovement");
        var projectileAges = rules["projectileAges"]?.Deserialize<Dictionary<string, int>>();
        rules.Remove("projectileAges");
        var motion = new SavedBattleMotion(movements ?? [], activeMovement ?? [], projectileAges ?? []);
        var input = Ioc.Resolve<IGameInputFacade>(GameInputDependencies.Facade);
        var history = GameRulesComposition.Install(GameInputCompatibility.ToRules(input.ReadRules(rules.ToJsonString())), installation, participants, contextOrders,
            simulation, progress, motion);
        var afterItems = Ioc.Resolve<ICommandReceiver>(SerializationDependencies.AfterRestoreItems);
        if (history is not null)
            afterItems.Receive(new CallbackCommand(history.Restore));
        RegisterIoCDependencyGamePlugins.Current.ScheduleRestore(mechanics, afterItems);
    }
}
