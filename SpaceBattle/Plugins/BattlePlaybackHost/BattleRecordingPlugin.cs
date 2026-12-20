using SpaceBattle.Lib;

namespace SpaceBattle.Plugins.BattlePlayback;

[DependsOn("battle-v1")]
[DependsOn("battle-presentation-v1")]
internal sealed class BattleRecordingPlugin(BattleHistory history) : IGamePlugin
{
    public const string Package = "battle-replay-v1";
    private static readonly GamePluginService<Action> Capture = GamePluginService<Action>.Declare("Plugins.BattleReplay.Capture");
    public void Configure(IGamePluginRegistration registration)
    {
        registration.RequireDependency(GameProjections.State);
        registration.RequireDependency(BattleRoundDependencies.Rounds);
        registration.RegisterService(Capture, services =>
        {
            var game = services.Resolve<string>(GamePluginDependencies.GameId);
            var participants = services.Resolve<IReadOnlyList<string>>(GamePluginDependencies.Participants);
            var project = services.Resolve<Func<PlayerIdentity, System.Text.Json.Nodes.JsonObject?>>(GameProjections.State.Key);
            var identity = new PlayerIdentity(participants[0], game, false);
            var recording = history.Open(game, participants);
            var rounds = services.Resolve<IBattleRounds>(BattleRoundDependencies.Rounds.Key);
            return () => CaptureFrame(recording, project(identity), rounds);
        });
        registration.RegisterMacroStep(BattleRoundDependencies.Maintenance, "Plugins.BattleReplay.BeforeMovement",
            BuildCapture, "Plugins.BattleReplay.CheckAbort", null);
        registration.RegisterMacroStep(BattleMechanicDependencies.Tick, "Plugins.BattleReplay.EndOfTick", BuildCapture,
            "Plugins.Battle.ResolveOutcome", null);
    }

    internal static void CaptureFrame(BattleHistory.Recording recording, System.Text.Json.Nodes.JsonObject? frame, IBattleRounds rounds)
    {
        if (frame is not null) recording.Add(frame, rounds.IsTurnDriven ? rounds.Number : null);
    }

    private static ICommand BuildCapture(IGamePluginServices services, object[] _) =>
        new CallbackCommand(services.Resolve<Action>(Capture.Key));
}
