using SpaceBattle.Lib;

namespace SpaceBattle.Examples;

public sealed class MultiStepMovementPlugin : IGamePlugin
{
    private static readonly GamePluginService<MultiStepMovementHistory> History =
        GamePluginService<MultiStepMovementHistory>.Declare("Plugins.MultiStepMovement.History");

    public void Configure(IGamePluginRegistration registration)
    {
        registration.ActivateAfterTick();
        registration.RegisterService(History, _ => new MultiStepMovementHistory());
        registration.RegisterService(MovementDependencies.HasPendingPath, services =>
            services.Resolve<MultiStepMovementHistory>(History.Key).HasPath);
        registration.RegisterCommand(MovementDependencies.WritePosition, WritePosition);
        registration.RegisterCommand(MovementDependencies.RecordPath, RecordPath);
        registration.RegisterCommand(WorldCollisionDependencies.Check, CheckCollisions);
        registration.RegisterSnapshotSection("multiStepMovement",
            services => services.Resolve<MultiStepMovementHistory>(History.Key).Save(),
            (services, data) => services.Resolve<MultiStepMovementHistory>(History.Key)
                .Restore(data, services.Resolve<IBattleContext>(BattleContextDependencies.Context).Storage));
    }

    private static ICommand WritePosition(IGamePluginServices services, object[] arguments) =>
        arguments is [IGameItem item, Vector position, ICommand write]
            ? new TrackMovementWriteCommand(write, () => (Vector)item.GetProperty(nameof(IMoving.Position)), position,
                () => { }, path => services.Resolve<ICommand>(MovementDependencies.RecordPath, item, path).Execute())
            : throw new ArgumentException("A position write requires a game item, a position and a write command.");

    private static ICommand RecordPath(IGamePluginServices services, object[] arguments) =>
        arguments is [IGameItem item, MovementSegment path]
            ? new CallbackCommand(() => services.Resolve<MultiStepMovementHistory>(History.Key).Record(item, path, services.Undo))
            : throw new ArgumentException("Recording a path requires a game item and a segment.");

    private static ICommand CheckCollisions(IGamePluginServices services, object[] arguments) =>
        arguments is [IReadOnlyCollection<IGameItem> items]
            ? new CallbackCommand(() =>
            {
                foreach (var frame in services.Resolve<MultiStepMovementHistory>(History.Key).TakeFrames(items))
                    services.Resolve<ICommand>(WorldCollisionDependencies.CheckFrame, frame).Execute();
            })
            : throw new ArgumentException("A world collision check requires a snapshot of game items.");
}
