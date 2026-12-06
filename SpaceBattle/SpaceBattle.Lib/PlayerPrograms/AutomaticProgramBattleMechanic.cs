using System.Text.Json;

namespace SpaceBattle.Lib;

internal sealed class AutomaticProgramBattleMechanic(IGameMechanicLifecycle lifecycle, IAutomaticProgramBattleState state,
    ICommand tick, Action onActivated) : IGamePlugin
{
    private readonly IGameMechanicLifecycle _lifecycle = lifecycle ?? throw new ArgumentNullException(nameof(lifecycle));
    private readonly IAutomaticProgramBattleState _state = state ?? throw new ArgumentNullException(nameof(state));
    private readonly ICommand _tick = tick ?? throw new ArgumentNullException(nameof(tick));
    private readonly Action _onActivated = onActivated ?? throw new ArgumentNullException(nameof(onActivated));

    public void Configure(IGamePluginRegistration registration)
    {
        registration.RegisterService(AutomaticProgramBattleRule.Battle, _ => _state);
        registration.RegisterLifecycle(_ =>
        {
            _onActivated();
            return _lifecycle;
        });
        registration.RegisterPhaseCommand(BattleMechanicDependencies.AfterCollisions, "Plugins.AutomaticPrograms.Tick",
            (_, _) => _tick);
        registration.RegisterSnapshotSection(AutomaticProgramBattleRule.Parameter,
            _ => JsonSerializer.SerializeToNode(_state.SavePrograms(), JsonSerializerOptions.Web),
            (_, node) => _state.RestorePrograms(node.Deserialize<Dictionary<string, PlayerProgram>>(JsonSerializerOptions.Web)
                ?? throw new FormatException("Expected programs in the automatic battle snapshot.")));
    }
}
