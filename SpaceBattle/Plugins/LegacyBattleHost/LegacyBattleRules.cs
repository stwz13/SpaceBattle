using App;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

public sealed class LegacyBattleRules(BattleSimulationModule simulation, IEnumerable<string> actions) : IGameRuleCompatibility
{
    public IReadOnlyCollection<string> Actions { get; } = actions.ToArray();

    public Action<JsonObject>? Install(IReadOnlyList<string> participants, JsonObject? saved)
    {
        if (participants.Count != 2)
        {
            if (saved is not null && BattleMechanicSnapshot.ReadLegacy(saved).Count > 0)
                throw new FormatException("Expected rule state for an active battle simulation.");
            return null;
        }

        var progress = saved?["battleProgress"]?.Deserialize<BattleProgress>();
        if (saved?["battleProgress"]?["Failed"]?.GetValue<bool>() == true)
            IoCRegistrar.Register(BattleExecution.RestoredFailure, _ => true);
        var motion = new SavedBattleMotion(
            saved?["movementSegments"]?.Deserialize<SavedMovement[]>() ?? [],
            saved?["activeMovement"]?.Deserialize<string[]>() ?? [],
            saved?["projectileAges"]?.Deserialize<Dictionary<string, int>>() ?? []);
        var state = simulation.Install(participants, progress, motion);
        if (saved is not null)
        {
            var next = Ioc.Resolve<ICommandReceiver>(SerializationDependencies.AfterRestoreItems);
            next.Receive(new CallbackCommand(state.History.Restore));
            var stateToRestore = BattleMechanicSnapshot.ReadLegacy(saved);
            if (stateToRestore.Count != 0)
            {
                RegisterIoCDependencyGamePlugins.Current.InstallBuiltIns();
                RegisterIoCDependencyGamePlugins.Current.ScheduleRestore(stateToRestore, next);
            }
        }

        return section =>
        {
            section["battleProgress"] = JsonSerializer.SerializeToNode(state.Progress.Current);
            if (state.Progress.Failed)
                section["battleProgress"]!["Failed"] = true;
            var movement = state.History.Save();
            section["movementSegments"] = JsonSerializer.SerializeToNode(movement.Segments);
            section["activeMovement"] = JsonSerializer.SerializeToNode(movement.Active);
            section["projectileAges"] = JsonSerializer.SerializeToNode(movement.ProjectileAges);
        };
    }
}
