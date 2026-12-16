using SpaceBattle.Lib;

namespace SpaceBattle.Plugins.BattlePlayback;

[DependsOn("battle-v1")]
[DependsOn("battle-presentation-v1")]
internal sealed class BattleRecordingPlugin(BattleHistory history, BattleEventStream stream) : IGamePlugin
{
    public const string Package = "battle-replay-v1";
    private static readonly GamePluginService<Action> Capture = GamePluginService<Action>.Declare("Plugins.BattleReplay.Capture");
    internal static readonly GamePluginService<BattleAbortRequest> Abort =
        GamePluginService<BattleAbortRequest>.Declare("Plugins.BattleReplay.Abort");

    public void Configure(IGamePluginRegistration registration)
    {
        var cursor = GamePluginService<BattleEventCursor>.Declare("Plugins.BattleReplay.Cursor");
        registration.RequireDependency(SimulationDependencies.Clock);
        registration.RequireDependency(BattleMechanicDependencies.Outcome);
        registration.RegisterService(cursor, services => new BattleEventCursor(
            services.Resolve<string>(GamePluginDependencies.GameId),
            services.Resolve<ISimulationClock>(SimulationDependencies.Clock.Key),
            services.Resolve<Func<BattleOutcome?>>(BattleMechanicDependencies.Outcome.Key), stream));
        registration.RegisterSnapshotSection("battleEventCursor",
            services => services.Resolve<BattleEventCursor>(cursor.Key).Save(),
            (services, data) => services.Resolve<BattleEventCursor>(cursor.Key).Restore(data));
        registration.RequireDependency(GameProjections.State);
        registration.RequireDependency(BattleRoundDependencies.Rounds);
        registration.RegisterService(Abort, _ => new BattleAbortRequest());
        registration.RegisterService(Capture, services =>
        {
            var game = services.Resolve<string>(GamePluginDependencies.GameId);
            var participants = services.Resolve<IReadOnlyList<string>>(GamePluginDependencies.Participants);
            var project = services.Resolve<Func<PlayerIdentity, System.Text.Json.Nodes.JsonObject?>>(GameProjections.State.Key);
            var identity = new PlayerIdentity(participants[0], game, false);
            var recording = history.Open(game, participants);
            var rounds = services.Resolve<IBattleRounds>(BattleRoundDependencies.Rounds.Key);
            return () =>
            {
                if (project(identity) is { } frame) recording.Add(frame, rounds.IsTurnDriven ? rounds.Number : null);
            };
        });
        registration.RegisterMacroStep(BattleRoundDependencies.Maintenance, "Plugins.BattleReplay.BeforeMovement",
            (services, _) => new CallbackCommand(() =>
            {
                if (services.Resolve<BattleAbortRequest>(Abort.Key).Requested)
                    services.Resolve<ICommand>(BattleMechanicDependencies.Draw).Execute();
                services.Resolve<Action>(Capture.Key)();
            }));
        registration.RegisterMacroStep(BattleMechanicDependencies.Tick, "Plugins.BattleReplay.EndOfTick", BuildCapture,
            "Plugins.Battle.ResolveOutcome", null);
    }

    private static ICommand BuildCapture(IGamePluginServices services, object[] _) =>
        new CallbackCommand(services.Resolve<Action>(Capture.Key));
}

internal sealed class BattleAbortRequest
{
    public bool Requested { get; set; }
}
