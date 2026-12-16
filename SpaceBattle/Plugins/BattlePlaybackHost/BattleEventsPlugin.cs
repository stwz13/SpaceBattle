using SpaceBattle.Lib;

namespace SpaceBattle.Plugins.BattlePlayback;

[DependsOn("battle-v1")]
internal sealed class BattleEventsPlugin(BattleEventStream stream) : IGamePlugin
{
    private readonly BattleEventStream _stream = stream ?? throw new ArgumentNullException(nameof(stream));

    public void Configure(IGamePluginRegistration registration)
    {
        var cursor = GamePluginService<BattleEventCursor>.Declare("Plugins.BattleReplay.Cursor");
        registration.RequireDependency(SimulationDependencies.Clock);
        registration.RequireDependency(BattleMechanicDependencies.Outcome);
        registration.RegisterService(cursor, services => new BattleEventCursor(
            services.Resolve<string>(GamePluginDependencies.GameId),
            services.Resolve<ISimulationClock>(SimulationDependencies.Clock.Key),
            services.Resolve<Func<BattleOutcome?>>(BattleMechanicDependencies.Outcome.Key), _stream));
        registration.RegisterSnapshotSection("battleEventCursor",
            services => services.Resolve<BattleEventCursor>(cursor.Key).Save(),
            (services, data) => services.Resolve<BattleEventCursor>(cursor.Key).Restore(data));
    }
}
